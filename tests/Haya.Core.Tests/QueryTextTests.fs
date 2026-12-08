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
    Assert.Equal("Types", ls[3])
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
    Assert.Equal(7, f.Length)
    Assert.StartsWith("... 4 more types", f[6])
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
    let link : Index.Link = { From = "a"; To = "b"; Kind = Index.Contains; Label = ""; Via = []; Direction = ""; Interaction = ""; Protocol = "" }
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
                        ComponentSource = "x.cs"; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = [] } ]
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
