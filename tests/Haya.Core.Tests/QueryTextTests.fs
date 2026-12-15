module QueryTextTests

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open QueryFixture
open Xunit

module J = Index.Json

// Renderers (QueryText.fs): Human (golden strings), Compact (the PoC format), Json (schema 1).

let private ix = lazy (build ())
let private human = QueryText.Human.defaults
let private defaults = Query.RelationOptions.defaults
let private show r = (Query.show ix.Value r).Value
let private relation way r o = (Query.relation ix.Value way r o).Value
let private lines (s: string) = s.Split '\n' |> List.ofArray

let private parse (s: string) =
    let doc = Flexi.Json.JsonValue.Parse s
    Assert.Equal(1, J.getInt "schema" doc)
    doc

let private page noun (f: Query.Filters) =
    match Query.ls ix.Value noun { Query.ListOptions.empty with Filters = f } with
    | Ok p -> p
    | Error e -> failwith e

let private find terms =
    match Query.find ix.Value terms Query.FindOptions.defaults with
    | Ok f -> f
    | Error e -> failwith e

// ---------------------------------------------------------------- Human

[<Fact>]
let ``Human ls aligns columns and shows names`` () =
    let p = page Resolve.Noun.App { Query.Filters.empty with Systems = [ "Billing" ] }
    let text = QueryText.Human.ls human p
    let expected =
        "FraudCheck             Billing team   uses 0 · used-by 2 · users 0   FraudCheck does things\n"
        + "Gateway [deprecated]   Billing team   uses 0 · used-by 1 · users 0   Gateway does things\n"
        + "PaymentsApi            Billing team   uses 1 · used-by 1 · users 0   PaymentsApi does things"
    Assert.Equal(expected, text)

[<Fact>]
let ``Human ids flag prefixes the id`` () =
    let p = page Resolve.Noun.System Query.Filters.empty
    let text = QueryText.Human.ls { Ids = true } p
    Assert.StartsWith("sys:billing", text)
    Assert.DoesNotContain("sys:", QueryText.Human.ls human p)

[<Fact>]
let ``Human ls says when nothing matches and how to page`` () =
    Assert.Equal("No apps match.", QueryText.Human.ls human (page Resolve.Noun.App { Query.Filters.empty with Owners = [ "x" ] }))
    let two = match Query.ls ix.Value Resolve.Noun.App { Query.ListOptions.empty with Limit = Some 2 } with Ok p -> p | Error e -> failwith e
    Assert.Contains("(1-2 of 6; --offset 2 for more)", QueryText.Human.ls human two)

[<Fact>]
let ``Human app show`` () =
    let text = QueryText.Human.show human (show (appRef ix.Value "Billing" "FraudCheck"))
    let expected =
        "FraudCheck  ·  app in Billing\n"
        + "FraudCheck does things\n\n"
        + "Owner       Billing team\n"
        + "Repository  org/fraudcheck\n"
        + "Tech        Node.js\n"
        + "Kind        Api\n"
        + "Tier        2\n"
        + "Lifecycle   production\n\n"
        + "Used by (2)\n"
        + "  BasketApi (Ordering)   \"Score order\"    HTTPS\n"
        + "  Gateway (Ordering)     \"Screen order\"   HTTPS\n"
        + "Uses (0)\n"
        + "Types       9   (haya type ls --app Billing/FraudCheck)"
    Assert.Equal(expected, text)

[<Fact>]
let ``Human used-by tree`` () =
    let text = QueryText.Human.relation human (relation Index.In (appRef ix.Value "Billing" "PaymentsApi") defaults)
    Assert.Equal("PaymentsApi\n└── BasketApi (Ordering)   \"Take payment\"   HTTPS", text)
    let none = QueryText.Human.relation human (relation Index.Out (appRef ix.Value "Billing" "FraudCheck") defaults)
    Assert.Equal("FraudCheck\n  (uses nothing)", none)

[<Fact>]
let ``Human system roll-up and expand`` () =
    let by = QueryText.Human.relation human (relation Index.In (systemRef ix.Value "Billing") defaults)
    Assert.Equal("Billing\n└── Ordering   3 edges", by)
    let up = QueryText.Human.relation human (relation Index.Out (systemRef ix.Value "Ordering") defaults)
    Assert.Equal("Ordering\n├── Billing   3 edges\n└── Shipping   1 edge", up)
    let expanded = QueryText.Human.relation human (relation Index.In (systemRef ix.Value "Billing") { defaults with Expand = true })
    let ls = lines expanded
    Assert.Equal("Billing", ls[0])
    Assert.Equal("└── Ordering", ls[1])
    Assert.Contains("    ├── BasketApi (Ordering) -> FraudCheck (Billing)   \"Score order\"   HTTPS", ls)
    Assert.Contains("    └── Gateway (Ordering) -> FraudCheck (Billing)   \"Screen order\"   HTTPS", ls)

[<Fact>]
let ``Human impact`` () =
    let i = (Query.impact ix.Value false (appRef ix.Value "Billing" "FraudCheck")).Value
    let text = QueryText.Human.impact human i
    let expected =
        "If FraudCheck goes down: 3 apps, 3 teams affected\n\n"
        + "  BasketApi   Ordering team   directly   needs FraudCheck \"Score order\"\n"
        + "  Gateway     Ordering team   directly   needs FraudCheck \"Screen order\"\n"
        + "  Dispatch    Shipping team   hop 2      needs BasketApi \"Notify\"\n\n"
        + "Teams: Ordering team (BasketApi, Gateway); Shipping team (Dispatch)"
    Assert.Equal(expected.Replace("3 teams", "2 teams"), text)

[<Fact>]
let ``Human find groups and caps types`` () =
    let text = QueryText.Human.find human (find [ "fraud" ])
    let ls = lines text
    Assert.Equal("Apps", ls[0])
    Assert.StartsWith("  FraudCheck", ls[1])
    Assert.Equal("Repos", ls[3])
    Assert.Contains("https://github.com/org/fraudcheck", ls[4])
    Assert.Equal("Types", ls[6])
    Assert.Equal("  (4 more, haya type ls --app Billing/FraudCheck for all)", ls[ls.Length - 1])
    Assert.Equal(5, ls |> List.filter (fun l -> l.Contains "Billing/FraudCheck   " && l.Contains ".cs:")  |> List.length)
    Assert.Equal("No matches for 'zzz'.", QueryText.Human.find human (find [ "zzz" ]))

[<Fact>]
let ``Human type show is full`` () =
    let text = QueryText.Human.show human (show (typeRef ix.Value "PaymentService"))
    Assert.StartsWith("PaymentService  ·  type in Billing/PaymentsApi\nTakes payments\n\nSource", text)
    Assert.Contains("Source      Payments.cs:10", text)
    Assert.Contains("Responsibilities\n  - Takes payments", text)
    Assert.Contains("Constructors\n  (CardGateway gateway)", text)
    Assert.Contains("  method Pay(string id): Task", text)
    Assert.Contains("Uses (1)\n  CardGateway (PaymentsApi)", text)
    Assert.Contains("Used by (0)", text)
    Assert.Contains("Collaborators (1)", text)
    Assert.False(text.Contains(char 27))

[<Fact>]
let ``Human system and owner show`` () =
    let s = QueryText.Human.show human (show (systemRef ix.Value "Billing"))
    Assert.StartsWith("Billing  ·  system", s)
    Assert.Contains("Apps (3)", s)
    Assert.Contains("Used by (1)\n  Ordering   3 edges", s)
    let o = QueryText.Human.show human (show (Resolve.ownerRef "Billing team"))
    Assert.StartsWith("Billing team  ·  owner", o)
    Assert.Contains("Lifecycle   production 2, deprecated 1", o)
    Assert.Contains("Tier        1: 1 app, 2: 1 app, 3: 1 app", o)

// ---------------------------------------------------------------- Compact

[<Fact>]
let ``Compact ls and find have ids, one line per hit`` () =
    let p = page Resolve.Noun.App { Query.Filters.empty with Systems = [ "Billing" ] }
    let ls = lines (QueryText.Compact.ls p)
    Assert.Equal(3, ls.Length)
    Assert.StartsWith("app:billing_fraud_check  app  FraudCheck uses 0 used-by 2 users 0 — FraudCheck does things", ls[0].Replace(appId ix.Value "Billing" "FraudCheck", "app:billing_fraud_check"))
    Assert.Contains("Gateway [deprecated]", ls[1])
    let two = match Query.ls ix.Value Resolve.Noun.Type { Query.ListOptions.empty with Filters = { Query.Filters.empty with Systems = [ "Billing" ] }; Limit = Some 2 } with Ok p -> p | Error e -> failwith e
    let text = QueryText.Compact.ls two
    Assert.Contains("--offset 2", text)
    Assert.Contains("Payments.cs:", text)
    let f = lines (QueryText.Compact.find (find [ "fraud" ]))
    Assert.Equal(8, f.Length)
    Assert.StartsWith("... 4 more types", f[7])
    Assert.Equal("No matches.", QueryText.Compact.find (find [ "zzz" ]))

[<Fact>]
let ``Compact header`` () =
    Assert.Equal("haya index · 3m ago · 12 entities", QueryText.Compact.header "3m ago" 12)

[<Fact>]
let ``Compact show is the PoC get`` () =
    let s = show (typeRef ix.Value "PaymentService")
    let concise = QueryText.Compact.show false s
    Assert.Contains("  type  PaymentService", concise)
    Assert.Contains("at: Payments.cs:10", concise)
    Assert.Contains("owner: Billing team", concise)
    Assert.Contains("links out:", concise)
    Assert.DoesNotContain("members:", concise)
    let full = QueryText.Compact.show true s
    Assert.Contains("method Pay(string id): Task", full)
    Assert.Contains("constructors:", full)
    Assert.Contains("-> uses", full)
    let owner = QueryText.Compact.show false (show (Resolve.ownerRef "Ordering team"))
    Assert.Contains("owner:Ordering team  owner  Ordering team", owner)
    Assert.Contains("uses (rolled up):", owner)

[<Fact>]
let ``Compact relation draws arrows and via`` () =
    let r = QueryText.Compact.relation (relation Index.Out (typeRef ix.Value "PaymentService") defaults)
    Assert.Contains("-> uses  ", r)
    Assert.Contains("CardGateway", r)
    let a = QueryText.Compact.relation (relation Index.In (appRef ix.Value "Billing" "FraudCheck") defaults)
    Assert.Contains("<- collaborates \"Score order\" [HTTPS]  ", a)
    let sys = QueryText.Compact.relation (relation Index.In (systemRef ix.Value "Billing") { defaults with Expand = true })
    Assert.Contains("<- system  Ordering  3 edges", sys)
    Assert.Contains("BasketApi -> FraudCheck \"Score order\" [HTTPS]", sys)

[<Fact>]
let ``Compact relation caps long output`` () =
    let link : Index.Link = { From = "a"; To = "b"; Kind = Index.Contains; Label = ""; Via = []; Direction = ""; Interaction = ""; Protocol = ""; Responsibilities = [] }
    let e = ix.Value.Entities.Head
    let branch : Index.Branch = { Link = link; Way = Index.Out; Entity = e; Children = [] }
    let r : Query.Relation =
        { Root = Resolve.refOfEntity e; RootEntity = Some e; Way = Index.Out; Depth = 1
          Branches = List.replicate 80 branch; Rollups = []; Expanded = false }
    let ls = lines (QueryText.Compact.relation r)
    Assert.Equal(QueryText.Compact.MaxNeighbourLines + 1, ls.Length)
    Assert.Contains("--edges", ls[ls.Length - 1])

[<Fact>]
let ``Compact impact is the PoC format`` () =
    let i = (Query.impact ix.Value false (appRef ix.Value "Billing" "FraudCheck")).Value
    let text = QueryText.Compact.impact i
    Assert.StartsWith("FraudCheck down → 3 apps, 2 teams", text)
    Assert.Contains("hop 1:", text)
    Assert.Contains("needs FraudCheck \"Score order\"", text)
    Assert.Contains("teams:\n  Ordering team: BasketApi, Gateway", text)

// ---------------------------------------------------------------- Json

[<Fact>]
let ``Json for every verb parses and has schema 1`` () =
    let fraud = appRef ix.Value "Billing" "FraudCheck"
    let docs =
        [ QueryText.Json.ls (page Resolve.Noun.App Query.Filters.empty)
          QueryText.Json.show (show fraud)
          QueryText.Json.show (show (typeRef ix.Value "PaymentService"))
          QueryText.Json.show (show (systemRef ix.Value "Billing"))
          QueryText.Json.show (show (Resolve.ownerRef "Billing team"))
          QueryText.Json.relation (relation Index.In fraud defaults)
          QueryText.Json.relation (relation Index.In (systemRef ix.Value "Billing") { defaults with Expand = true })
          QueryText.Json.impact (Query.impact ix.Value false fraud).Value
          QueryText.Json.find (find [ "fraud" ]) ]
    for d in docs do parse d |> ignore

[<Fact>]
let ``Json show uses the design's keys`` () =
    let doc = parse (QueryText.Json.show (show (appRef ix.Value "Billing" "FraudCheck")))
    Assert.Equal("app", J.getStr "kind" doc)
    Assert.Equal("FraudCheck", J.getStr "name" doc)
    Assert.Equal("Billing team", J.getStr "owner" doc)
    Assert.Equal("Node.js", J.getStr "tech" doc)
    Assert.Equal("Billing", J.getStr "name" (J.prop "system" doc).Value)
    let usedBy = J.items "usedBy" doc
    Assert.Equal(2, usedBy.Length)
    Assert.Equal("Score order", J.getStr "label" (usedBy |> List.find (fun x -> J.getStr "name" x = "BasketApi")))
    Assert.Equal(0, (J.items "uses" doc).Length)

[<Fact>]
let ``Json relation key follows the way`` () =
    let fraud = appRef ix.Value "Billing" "FraudCheck"
    let by = parse (QueryText.Json.relation (relation Index.In fraud defaults))
    Assert.Equal(2, (J.items "usedBy" by).Length)
    Assert.True((J.prop "uses" by).IsNone)
    let up = parse (QueryText.Json.relation (relation Index.Out (systemRef ix.Value "Ordering") { defaults with Expand = true }))
    let roll = J.items "uses" up
    Assert.Equal(2, roll.Length)
    Assert.Equal(3, J.getInt "count" (roll |> List.find (fun x -> J.getStr "name" x = "Billing")))

[<Fact>]
let ``Json find, ls and impact`` () =
    let f = parse (QueryText.Json.find (find [ "fraud" ]))
    Assert.Equal(9, J.getInt "total" (J.prop "types" f).Value)
    Assert.Equal(4, J.getInt "more" (J.prop "types" f).Value)
    let l = parse (QueryText.Json.ls (page Resolve.Noun.Owner Query.Filters.empty))
    Assert.Equal(3, J.getInt "total" l)
    let i = parse (QueryText.Json.impact (Query.impact ix.Value false (appRef ix.Value "Billing" "FraudCheck")).Value)
    Assert.Equal(3, (J.items "apps" i).Length)

[<Fact>]
let ``Json resolution errors`` () =
    let r = Resolve.resolve ix.Value Resolve.Noun.App "Gateway"
    let doc = parse (QueryText.Json.resolution Resolve.Noun.App "Gateway" r).Value
    Assert.Equal("ambiguous", J.getStr "error" doc)
    Assert.Equal(2, (J.items "candidates" doc).Length)
    let miss = Resolve.resolve ix.Value Resolve.Noun.App "paymnts"
    Assert.Equal("not_found", J.getStr "error" (parse (QueryText.Json.resolution Resolve.Noun.App "paymnts" miss).Value))
    Assert.True((QueryText.Json.resolution Resolve.Noun.App "x" (Resolve.Found (appRef ix.Value "Billing" "Gateway"))).IsNone)

// ---------------------------------------------------------------- events

[<Fact>]
let ``Impact through events says which queue and publisher`` () =
    let app name kind (collabs: (string * Interaction * string) list) : App =
        let m : AppDescriptor =
            { Name = name; Description = ""; System = "Shop"; Repository = ""; Owner = name + " team"; Tech = ""; Kind = kind; Lifecycle = "production"; Tier = "1"; Tags = [] }
        App.ofDescriptors
            [ yield AppDecl m
              for (target, interaction, what) in collabs ->
                  Collaborator
                      { Direction = Interaction.direction interaction None Direction.Downstream; Interaction = interaction; Tech = ""; Protocol = ""; DataDescription = what; Description = ""
                        Name = target; System = ""; Relationship = Relationship.Internal; ComponentName = "Svc"
                        ComponentSource = "x.cs"; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = [] } ]
    let apps =
        [ app "Bus" AppKind.Queue []
          app "Pub" AppKind.Api [ "Bus", Interaction.Publishes, "OrderPlaced" ]
          app "Sub1" AppKind.Worker [ "Bus", Interaction.Consumes, "orders" ] ]
    let index = Index.ofGraph (Graph.ofApps Detail.Members apps) []
    let pub = Resolve.refOfEntity index.ById["app:shop_pub"]
    let i = (Query.impact index true pub).Value
    Assert.Contains("consumes Bus \"orders\" from Pub", QueryText.Compact.impact i)
    Assert.Contains("consumes Bus \"orders\" from Pub", QueryText.Human.impact human i)
    Assert.Contains("\"queue\"", (QueryText.Json.impact i).Replace("\":\"", "\": \""))

// ---------------------------------------------------------------- responsibilities on a link (ADR045)

module Links =
    let private collab name direction desc comp (rs: string list) : Descriptor =
        Collaborator
            { Direction = direction; Interaction = Interaction.Unspecified; Tech = ""; Protocol = ""; DataDescription = desc; Description = ""
              Name = name; System = ""; Relationship = Relationship.Internal; ComponentName = comp
              ComponentSource = "x.cs"; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = rs }

    let private index =
        lazy (
            let meta name : Descriptor =
                AppDecl { Name = name; Description = ""; System = "Shop"; Repository = ""; Owner = "Team"; Tech = ""; Kind = AppKind.Api; Lifecycle = ""; Tier = ""; Tags = [] }
            let orders =
                App.ofDescriptors
                    [ meta "Orders"
                      Responsibility { Description = "Takes orders"; ComponentName = "OrderService"; ComponentSource = "x.cs"; App = ""; Tags = [] }
                      Important { Description = "Core"; ComponentName = "OrderService"; ComponentSource = "x.cs"; Tags = []; App = ""; Responsibilities = [ "Takes orders" ] }
                      collab "Payments" Direction.Downstream "Charge" "OrderService" [ "Takes payment" ]
                      collab "Browser" Direction.Upstream "Order" "OrderService" [ "Takes orders" ] ]
            let payments =
                App.ofDescriptors
                    [ meta "Payments"
                      Responsibility { Description = "Takes payment"; ComponentName = "Card"; ComponentSource = "y.cs"; App = ""; Tags = [] } ]
            Index.ofGraph (Graph.ofApps Detail.Members [ orders; payments ]) [])

    let private orderService () =
        let ix = index.Value
        Resolve.refOfEntity (ix.Entities |> List.find (fun e -> e.Kind = Index.Type && e.Name = "OrderService"))

    [<Fact>]
    let ``Compact show names what a class uses, serves and is important for`` () =
        let ix = index.Value
        let text = QueryText.Compact.show false (Query.show ix (orderService ())).Value
        Assert.Contains("important for: Takes orders", text)
        Assert.Contains("responsibilities used: Takes payment", text)
        Assert.Contains("serves: Takes orders", text)

    [<Fact>]
    let ``Compact show full and relations print the responsibilities beside the link`` () =
        let ix = index.Value
        let full = QueryText.Compact.show true (Query.show ix (orderService ())).Value
        Assert.Contains("(responsibilities used: Takes payment)", full)
        Assert.Contains("(serves: Takes orders)", full)
        let r = (Query.relation ix Index.Out (orderService ()) { Query.RelationOptions.defaults with Edges = [ Index.Collaborates ] }).Value
        Assert.Contains("collaborates \"Charge\" (responsibilities used: Takes payment)", QueryText.Compact.relation r)

    [<Fact>]
    let ``Human show lists the responsibilities of a class`` () =
        let text = QueryText.Human.show QueryText.Human.defaults (Query.show index.Value (orderService ())).Value
        Assert.Contains("Important for", text)
        Assert.Contains("Responsibilities used", text)
        Assert.Contains("Serves", text)
        Assert.Contains("(responsibilities used: Takes payment)", text)

    [<Fact>]
    let ``Json show carries the responsibilities of the links and noteworthyFor`` () =
        let doc = Flexi.Json.JsonValue.Parse (QueryText.Json.show (Query.show index.Value (orderService ())).Value)
        let strings name (v: Flexi.Json.JsonValue) = J.items name v |> List.map (function Flexi.Json.JsonValue.String x -> x | _ -> "")
        Assert.Equal<string list>([ "Takes orders" ], strings "noteworthyFor" doc)
        let collaborators = J.items "collaborators" doc
        let named = collaborators |> List.map (fun c -> J.getStr "name" c, strings "responsibilities" c) |> List.sort
        Assert.Equal<(string * string list) list>([ "Browser", [ "Takes orders" ]; "Payments", [ "Takes payment" ] ], named)

// ---------------------------------------------------------------- code metrics and the unplaced code (ADR038)

module Metrics =
    let private mx = lazy (MetricsFixture.build ())
    let private un = lazy (MetricsFixture.buildUnplaced ())

    let private lsOf (index: Index.Index) noun (o: Query.ListOptions) =
        match Query.ls index noun o with
        | Ok p -> p
        | Error e -> failwith e

    let private bySize = { Query.ListOptions.empty with Sort = Some Query.SortKey.Size }

    [<Fact>]
    let ``Human ls adds the density, the worst method and the annotated share, a dash where nothing was measured`` () =
        let expected =
            "Charlie   Team X   uses 0 · used-by 0 · users 0   cog/100 10.0   worst 6    annotated 100%   shop app\n"
            + "Alpha     Team X   uses 0 · used-by 0 · users 0   cog/100 10.0   worst 3    annotated 50%    shop app\n"
            + "Echo      Team Z   uses 0 · used-by 0 · users 0   cog/100 40.0   worst 12   annotated 100%   shop app\n"
            + "Bravo     Team Y   uses 0 · used-by 0 · users 0   cog/100 30.0   worst 9    annotated 100%   shop app\n"
            + "Delta     Team Y   uses 0 · used-by 0 · users 0   -              -          -                shop app\n"
            + "Foxtrot   Team Z   uses 0 · used-by 0 · users 0   -              -          -                shop app"
        // by size, so Charlie (300 lines of code) is first
        Assert.Equal(expected, QueryText.Human.ls human (lsOf mx.Value Resolve.Noun.App bySize))

    [<Fact>]
    let ``Human ls of systems has the same columns`` () =
        let expected =
            "Shop     4 apps   cog/100 11.8   worst 9    annotated 82%\n"
            + "Tools    1 app    cog/100 40.0   worst 12   annotated 100%\n"
            + "Legacy   1 app    -              -          -"
        Assert.Equal(expected, QueryText.Human.ls human (lsOf mx.Value Resolve.Noun.System bySize))

    [<Fact>]
    let ``Compact ls puts one cog, worst and types segment before the summary, and nothing for what was not measured`` () =
        let expected =
            "app:shop_charlie  app  Charlie uses 0 used-by 0 users 0 cog/100 10.0 worst 6 types 1 — shop app\n"
            + "app:shop_alpha  app  Alpha uses 0 used-by 0 users 0 cog/100 10.0 worst 3 types 2 — shop app\n"
            + "app:tools_echo  app  Echo uses 0 used-by 0 users 0 cog/100 40.0 worst 12 types 1 — shop app\n"
            + "app:shop_bravo  app  Bravo uses 0 used-by 0 users 0 cog/100 30.0 worst 9 types 1 — shop app\n"
            + "app:shop_delta  app  Delta uses 0 used-by 0 users 0 — shop app\n"
            + "app:legacy_foxtrot  app  Foxtrot uses 0 used-by 0 users 0 — shop app"
        Assert.Equal(expected, QueryText.Compact.ls (lsOf mx.Value Resolve.Noun.App bySize))
        let systems = QueryText.Compact.ls (lsOf mx.Value Resolve.Noun.System { bySize with Sort = Some Query.SortKey.Density })
        Assert.Equal(
            "sys:tools  system  Tools cog/100 40.0 worst 12 types 1  1 app\n"
            + "sys:shop  system  Shop cog/100 11.8 worst 9 types 4  4 apps\n"
            + "sys:legacy  system  Legacy  1 app",
            systems)

    [<Fact>]
    let ``Compact find carries the segment as well`` () =
        let found = Query.find mx.Value [ "shop" ] { Query.FindOptions.defaults with Limit = 2; Sort = Some Query.SortKey.Size } |> Result.defaultWith failwith
        let text = QueryText.Compact.find found
        Assert.Contains("app:shop_charlie  app  Charlie uses 0 used-by 0 users 0 cog/100 10.0 worst 6 types 1", text)
        Assert.Contains("sys:shop  system  Shop cog/100 11.8 worst 9 types 4  4 apps", text)

    [<Fact>]
    let ``Json ls adds the raw metrics only, and none for what was not measured`` () =
        let doc = parse (QueryText.Json.ls (lsOf mx.Value Resolve.Noun.App bySize))
        let item name = J.items "items" doc |> List.find (fun i -> J.getStr "name" i = name)
        let metrics = (J.prop "metrics" (item "Alpha")).Value
        Assert.Equal(200, J.getInt "lloc" metrics)
        Assert.Equal(20, J.getInt "cogc" metrics)
        Assert.Equal(2, J.getInt "types" metrics)
        Assert.Equal(3, J.getInt "maxCogC" metrics)
        Assert.Equal(1, J.getInt "annotatedTypes" metrics)
        // raw sums: a derived average is never written
        let text = QueryText.Json.ls (lsOf mx.Value Resolve.Noun.App bySize)
        Assert.DoesNotContain("density", text)
        Assert.DoesNotContain("typical", text)
        Assert.DoesNotContain("share", text)
        Assert.Equal(None, J.prop "metrics" (item "Delta"))
        Assert.Equal(None, J.prop "unplaced" doc)

    [<Fact>]
    let ``Json ls of types carries the metrics of a type, and a type measured nowhere has none`` () =
        let page = lsOf mx.Value Resolve.Noun.Type { bySize with Filters = { Query.Filters.empty with Apps = [ "Shop/Alpha" ] } }
        let doc = parse (QueryText.Json.ls page)
        let item name = J.items "items" doc |> List.find (fun i -> J.getStr "name" i = name)
        Assert.Equal(100, J.getInt "lloc" (J.prop "metrics" (item "A1")).Value)
        Assert.Equal(8, J.getInt "maxCogC" (J.prop "metrics" (item "A2")).Value)
        Assert.Equal(None, J.prop "metrics" (item "A3"))
        // types have no text columns for them
        Assert.DoesNotContain("cog/100", QueryText.Human.ls human page)
        Assert.DoesNotContain("cog/100", QueryText.Compact.ls page)

    [<Fact>]
    let ``The unplaced code follows the system rows in text and compact, and is a field of the json`` () =
        let page = lsOf un.Value Resolve.Noun.System Query.ListOptions.empty
        Assert.Equal(
            "S   2 apps   cog/100 12.5   worst 1   annotated 50%\n\nunplaced: 1 type, 8 lines of code (in shared projects no app reaches)",
            QueryText.Human.ls human page)
        Assert.Equal(
            "sys:s  system  S cog/100 12.5 worst 1 types 4  2 apps\nunplaced: 1 type, 8 lines of code (in shared projects no app reaches)",
            QueryText.Compact.ls page)
        let unplaced = (J.prop "unplaced" (parse (QueryText.Json.ls page))).Value
        Assert.Equal(1, J.getInt "types" unplaced)
        Assert.Equal(8, J.getInt "lloc" unplaced)
        // 12 types are plural
        let many = { page with Unplaced = Some { page.Unplaced.Value with Types = 12; Total = { page.Unplaced.Value.Total with Lloc = 131 } } }
        Assert.Contains("unplaced: 12 types, 131 lines of code (in shared projects no app reaches)", QueryText.Compact.ls many)

    [<Fact>]
    let ``The unplaced line stays before the note about more pages`` () =
        let page = { lsOf un.Value Resolve.Noun.System Query.ListOptions.empty with Total = 3 }
        let text = QueryText.Human.ls human page
        Assert.True(text.IndexOf "unplaced:" < text.IndexOf "--offset")

    [<Fact>]
    let ``Without metrics or unplaced code the lists are as they were`` () =
        for noun in [ Resolve.Noun.System; Resolve.Noun.App; Resolve.Noun.Owner ] do
            let p = page noun Query.Filters.empty
            Assert.Equal(None, p.Unplaced)
            for text in [ QueryText.Human.ls human p; QueryText.Compact.ls p; QueryText.Json.ls p ] do
                Assert.DoesNotContain("cog/100", text)
                Assert.DoesNotContain("unplaced", text)
                Assert.DoesNotContain("metrics", text)

    [<Fact>]
    let ``show lists apps without the metric columns`` () =
        let owner = (Query.show mx.Value (Resolve.refOfEntity (mx.Value.Entities |> List.find (fun e -> e.Kind = Index.System && e.Name = "Shop")))).Value
        Assert.DoesNotContain("cog/100", QueryText.Human.show human owner)
