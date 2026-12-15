module McpToolsTests

open Flexi.Json
open Haya.Core
open Xunit

// The MCP tool spec (McpTools.fs): schemas, and each tool over the QueryFixture index.

let private ix = lazy (QueryFixture.build ())

let private run tool (args: string) = McpTools.run ix.Value tool args

let private ok tool args =
    let r = run tool args
    Assert.False(r.IsError, r.Text)
    r.Text

let private err tool args =
    let r = run tool args
    Assert.True(r.IsError, r.Text)
    r.Text

let private lines (s: string) = s.Split('\n') |> Array.toList

// ---------------------------------------------------------------- the spec

let private schema (t: McpTools.Tool) = JsonValue.Parse t.InputSchema

let private required (t: McpTools.Tool) =
    match Index.Json.prop "required" (schema t) with
    | Some (JsonValue.Array xs) -> xs |> Array.toList |> List.map (fun x -> match x with JsonValue.String s -> s | _ -> "")
    | _ -> []

let private propertyNames (t: McpTools.Tool) =
    match Index.Json.prop "properties" (schema t) with
    | Some (JsonValue.Record props) -> props |> Array.map fst |> Array.toList
    | _ -> failwith "no properties"

[<Fact>]
let ``there are four tools`` () =
    Assert.Equal<string list>([ "find"; "show"; "relations"; "impact" ], McpTools.tools |> List.map (_.Name))

[<Fact>]
let ``every schema is a JSON object schema listing its required arguments`` () =
    for t in McpTools.tools do
        Assert.Equal("object", Index.Json.getStr "type" (schema t))
        Assert.NotEmpty(t.Description)
    Assert.Equal<string list>([], required McpTools.tools[0])
    for t in McpTools.tools |> List.skip 1 do
        Assert.Equal<string list>([ "name" ], required t)
    // required arguments are declared properties
    for t in McpTools.tools do
        for r in required t do
            Assert.Contains(r, propertyNames t)

[<Fact>]
let ``the schemas declare the documented arguments`` () =
    let names (t: string) = McpTools.tools |> List.find (fun x -> x.Name = t) |> propertyNames |> Set.ofList
    Assert.Equal<Set<string>>(Set.ofList [ "terms"; "entity"; "system"; "owner"; "repo"; "lifecycle"; "tier"; "appKind"; "tech"; "app"; "tag"; "unused"; "noUses"; "edges"; "sort"; "descending"; "limit" ], names "find")
    Assert.Equal<Set<string>>(Set.ofList [ "name"; "entity"; "full" ], names "show")
    Assert.Equal<Set<string>>(Set.ofList [ "name"; "entity"; "direction"; "depth"; "edges"; "expand" ], names "relations")
    Assert.Equal<Set<string>>(Set.ofList [ "name"; "entity"; "throughEvents" ], names "impact")

[<Fact>]
let ``the tool list stays small`` () =
    let chars = McpTools.tools |> List.sumBy (fun t -> t.Name.Length + t.Description.Length + t.InputSchema.Length)
    // about 1.2K tokens at 4 characters a token
    Assert.True(chars < 4800, $"tools/list is {chars} characters")

// ---------------------------------------------------------------- arguments

[<Fact>]
let ``a bad call is an error answer, never an exception`` () =
    Assert.Contains("Unknown tool 'nope'", err "nope" "{}")
    Assert.Contains("not valid JSON", err "find" "{not json")
    Assert.Contains("must be a JSON object", err "find" "[1]")
    Assert.Contains("find entity=app", err "find" "{}")
    Assert.Contains("Argument 'name' is required", err "show" "")
    Assert.Contains("Unknown argument 'bogus' for show. Valid: name, entity, full.", err "show" """{"name":"Dispatch","bogus":1}""")
    Assert.Contains("Argument 'full' must be true or false", err "show" """{"name":"Dispatch","full":"yes"}""")
    Assert.Contains("Argument 'limit' must be a whole number", err "find" """{"terms":"a","limit":"many"}""")

[<Fact>]
let ``invalid enumerations name the valid values`` () =
    Assert.Contains("Invalid entity 'thing'. Valid: system, app, owner, repo, type.", err "show" """{"name":"Dispatch","entity":"thing"}""")
    Assert.Contains("Valid: app, system.", err "impact" """{"name":"Billing team","entity":"owner"}""")
    Assert.Contains("Invalid direction 'sideways'. Valid: uses, used-by, both.", err "relations" """{"name":"Dispatch","direction":"sideways"}""")
    let depth = err "relations" """{"name":"Dispatch","depth":0}"""
    Assert.Contains("Invalid depth 0. Valid: 1, 2, all.", depth)
    Assert.Contains("use impact", depth)
    Assert.Contains("Invalid depth", err "relations" """{"name":"Dispatch","depth":"deep"}""")
    Assert.Contains("Unknown edge kind 'calls'. Valid: contains, references, inherits, uses, collaborates.", err "relations" """{"name":"Dispatch","edges":"calls"}""")

// ---------------------------------------------------------------- find

[<Fact>]
let ``find searches every kind and says how many are shown`` () =
    let text = ok "find" """{"terms":"payments"}"""
    Assert.Contains("PaymentsApi", text)
    Assert.DoesNotContain("haya index", text)
    let last = (lines text) |> List.last
    Assert.Matches(@"^\d+ shown of \d+$", last)

[<Fact>]
let ``find with entity only lists every app`` () =
    let text = ok "find" """{"entity":"app"}"""
    let apps = lines text |> List.filter (fun l -> l.Contains "  app  ")
    Assert.True(apps.Length > 1)
    Assert.Equal($"{apps.Length} shown of {apps.Length}", lines text |> List.last)

[<Fact>]
let ``find star behaves like no terms`` () =
    Assert.Equal(ok "find" """{"entity":"app"}""", ok "find" """{"terms":"*","entity":"app"}""")
    Assert.Equal(ok "find" """{"entity":"app"}""", ok "find" """{"terms":" * ** ","entity":"app"}""")

[<Fact>]
let ``find with a filter and no terms or entity lists apps`` () =
    let text = ok "find" """{"appKind":"Api"}"""
    Assert.Matches(@"^\d+ shown of \d+$", lines text |> List.last)
    Assert.DoesNotContain("  owner  ", text)

[<Fact>]
let ``find with terms and filters still ranks`` () =
    let text = ok "find" """{"terms":"gateway","entity":"app"}"""
    Assert.Equal(2, lines text |> List.filter (fun l -> l.Contains "  app  Gateway") |> List.length)

[<Fact>]
let ``find with nothing names the valid ways to list`` () =
    for args in [ "{}"; """{"terms":"*"}"""; """{"terms":"  "}""" ] do
        let e = err "find" args
        Assert.Contains("find entity=app", e)
        Assert.Contains("find appKind=Service", e)

[<Fact>]
let ``find listing says how to see the rest when the limit cut it`` () =
    let text = ok "find" """{"entity":"app","limit":1}"""
    Assert.Contains("raise limit or narrow with a filter", text)
    Assert.Matches(@"^1 shown of \d+$", lines text |> List.last)

[<Fact>]
let ``find with no match says so`` () =
    Assert.Equal("No matches.", ok "find" """{"terms":"zzzzqqq"}""")

[<Fact>]
let ``find with entity lists that kind only`` () =
    let text = ok "find" """{"terms":"gateway","entity":"app"}"""
    Assert.DoesNotContain("  type  ", text)
    Assert.Equal(2, lines text |> List.filter (fun l -> l.Contains "  app  Gateway") |> List.length)
    Assert.Equal("2 shown of 2", lines text |> List.last)

[<Fact>]
let ``find filters narrow and a count shows what the limit hid`` () =
    let text = ok "find" """{"terms":"api","entity":"app","owner":"Billing team","limit":1}"""
    Assert.Equal(1, lines text |> List.filter (fun l -> l.Contains "  app  ") |> List.length)
    let total = (lines text |> List.last)
    Assert.Matches(@"^1 shown of \d+$", total)
    Assert.DoesNotContain("--offset", text)

[<Fact>]
let ``find takes tier as a number and filters as lists`` () =
    let text = ok "find" """{"terms":"api","entity":"app","tier":1,"system":["Billing","Ordering"]}"""
    Assert.Contains("PaymentsApi", text)
    Assert.Contains("BasketApi", text)
    Assert.DoesNotContain("FraudCheck", text)

[<Fact>]
let ``find rejects a filter the kind does not have`` () =
    let text = err "find" """{"terms":"x","entity":"system","tech":".NET"}"""
    Assert.Contains("does not take 'tech'", text)
    Assert.DoesNotContain("--", text)
    Assert.Contains("needs the app or system argument", err "find" """{"terms":"x","entity":"type"}""")

[<Fact>]
let ``find with entity type lists the types of one app`` () =
    let text = ok "find" """{"terms":"fraud","entity":"type","app":"FraudCheck","limit":3}"""
    Assert.Equal(3, lines text |> List.filter (fun l -> l.Contains "  type  ") |> List.length)
    Assert.Matches(@"^3 shown of \d+$", lines text |> List.last)

[<Fact>]
let ``find points to the rest of the types without CLI syntax`` () =
    let text = ok "find" """{"terms":"fraud"}"""
    Assert.Contains("more types: find with entity=type and app=", text)
    Assert.DoesNotContain("haya type ls", text)

// ---------------------------------------------------------------- show

[<Fact>]
let ``show answers by name`` () =
    let text = ok "show" """{"name":"PaymentsApi"}"""
    Assert.Contains("PaymentsApi", text)
    Assert.Contains("owner: Billing team", text)
    Assert.DoesNotContain("Resolved", text)
    Assert.DoesNotContain("haya index", text)

[<Fact>]
let ``show says when the name was not an exact match`` () =
    let text = ok "show" """{"name":"paymentsapi"}"""
    // an exact name in another case is still exact; a prefix is not
    Assert.DoesNotContain("Resolved", text)
    let prefixed = ok "show" """{"name":"FraudChe"}"""
    Assert.StartsWith("Resolved 'FraudChe' to app Billing/FraudCheck\n", prefixed)

[<Fact>]
let ``show qualified names and entity`` () =
    Assert.StartsWith("app:", ok "show" """{"name":"Ordering/Gateway"}""")
    let team = ok "show" """{"name":"Billing team","entity":"owner"}"""
    Assert.Contains("owner:Billing team", team)
    let full = ok "show" """{"name":"PaymentsApi","full":true}"""
    Assert.True(full.Length > (ok "show" """{"name":"PaymentsApi"}""").Length)

[<Fact>]
let ``show lists candidates for an ambiguous name`` () =
    let text = err "show" """{"name":"Gateway"}"""
    Assert.Contains("Ambiguous: 'Gateway' matches 2.", text)
    Assert.Contains("  app: Billing/Gateway", text)
    Assert.Contains("  app: Ordering/Gateway", text)
    let across = err "show" """{"name":"payments"}"""
    Assert.Contains("  app: Billing/PaymentsApi", across)
    Assert.Contains("  type: ", across)

[<Fact>]
let ``show suggests names for an unknown one`` () =
    let text = err "show" """{"name":"Paymnts"}"""
    Assert.StartsWith("No match for 'Paymnts'.", text)
    Assert.Contains("Did you mean:", text)
    Assert.Contains("  app: Billing/PaymentsApi", text)

[<Fact>]
let ``show with entity points at the other kind that has the name`` () =
    let text = err "show" """{"name":"Billing","entity":"app"}"""
    Assert.StartsWith("No app 'Billing'.", text)
    Assert.Contains("There is system 'Billing': repeat with entity=system.", text)
    Assert.DoesNotContain("haya ", text)

// ---------------------------------------------------------------- relations

[<Fact>]
let ``relations gives both directions with completeness lines`` () =
    let text = ok "relations" """{"name":"BasketApi"}"""
    Assert.Contains("uses:", text)
    Assert.Contains("used by:", text)
    Assert.Contains("-> collaborates", text)
    Assert.Contains("<- collaborates", text)
    // the root line appears once
    Assert.Equal(1, lines text |> List.filter (fun l -> l.StartsWith "app:" && l.Contains "  BasketApi") |> List.length)
    Assert.Contains("Complete at depth 1: 3 direct, 1 more at depth 2", text)
    Assert.Contains("Complete at depth 1: 1 direct, none more", text)

[<Fact>]
let ``relations says whether anything lies beyond the depth`` () =
    // Dispatch -> BasketApi -> FraudCheck, PaymentsApi
    let one = ok "relations" """{"name":"Dispatch","direction":"uses"}"""
    Assert.Contains("Complete at depth 1: 1 direct, 2 more at depth 2", one)
    let two = ok "relations" """{"name":"Dispatch","direction":"uses","depth":2}"""
    Assert.Contains("Complete at depth 2: 1 direct, 2 at depth 2", two)
    // a leaf
    let leaf = ok "relations" """{"name":"Billing/FraudCheck","direction":"uses"}"""
    Assert.Contains("(no links)", leaf)
    Assert.Contains("Complete at depth 1: 0 direct, none more", leaf)

[<Fact>]
let ``relations with one direction has one section`` () =
    let text = ok "relations" """{"name":"FraudCheck","direction":"used-by"}"""
    Assert.DoesNotContain("uses:", text)
    Assert.DoesNotContain("used by:", text)
    Assert.Contains("<- collaborates", text)
    Assert.Contains("Complete at depth 1: 2 direct, 1 more at depth 2", text)

[<Fact>]
let ``relations rolls up a system or an owner`` () =
    let text = ok "relations" """{"name":"Ordering","entity":"system","direction":"uses"}"""
    Assert.Contains("-> system  Billing  3 edges", text)
    Assert.Contains("Complete at depth 1: 2 direct, none more", text)
    let team = ok "relations" """{"name":"Ordering team","direction":"used-by"}"""
    Assert.Contains("<- owner  Shipping team  1 edge", team)
    let expanded = ok "relations" """{"name":"Ordering","entity":"system","direction":"uses","expand":true}"""
    Assert.Contains("BasketApi -> FraudCheck", expanded)
    let asString = ok "relations" """{"name":"Ordering","entity":"system","direction":"uses","expand":"true"}"""
    Assert.Equal(expanded, asString)

[<Fact>]
let ``relations resolves a name across kinds and notes it`` () =
    let text = ok "relations" """{"name":"Shipping","direction":"used-by"}"""
    // Shipping is a system and nothing else: resolved without a note
    Assert.DoesNotContain("Resolved", text)
    let note = ok "relations" """{"name":"Dispat","direction":"uses"}"""
    Assert.StartsWith("Resolved 'Dispat' to app Shipping/Dispatch\n", note)

[<Fact>]
let ``relations follows only the edges asked for`` () =
    let text = ok "relations" """{"name":"PaymentsApi","direction":"uses","edges":"collaborates,uses"}"""
    Assert.Contains("collaborates", text)
    let types = ok "relations" """{"name":"PaymentService","entity":"type","direction":"uses"}"""
    Assert.Contains("CardGateway", types)

[<Fact>]
let ``relations errors list candidates`` () =
    Assert.Contains("Ambiguous", err "relations" """{"name":"Gateway"}""")
    Assert.StartsWith("No match for 'Nope'", err "relations" """{"name":"Nope"}""")

// ---------------------------------------------------------------- impact

[<Fact>]
let ``impact states both readings`` () =
    let text = ok "impact" """{"name":"FraudCheck"}"""
    Assert.Contains("FraudCheck down → 3 apps, 2 teams", text)
    Assert.Equal("Complete: 3 apps, 2 teams (dependency reading; with events: same)", lines text |> List.last)

[<Fact>]
let ``impact through events leads with that reading`` () =
    let text = ok "impact" """{"name":"FraudCheck","throughEvents":true}"""
    Assert.Equal("Complete: 3 apps, 2 teams (with events; dependency reading: same)", lines text |> List.last)

[<Fact>]
let ``impact with events that differ states the other counts`` () =
    // a queue app Q consumed by Worker; Producer publishes to Q and depends on Core
    let collab (target: string) (what: string) : Analysis.CollaboratorDescriptor =
        let interaction = if what.StartsWith "Publishes" then Analysis.Interaction.Publishes elif what.StartsWith "Consumes" then Analysis.Interaction.Consumes else Analysis.Interaction.Unspecified
        { Direction = Analysis.Interaction.direction interaction None Analysis.Direction.Downstream; Interaction = interaction; Tech = ""; Protocol = ""; DataDescription = what; Description = what
          Name = target; System = "S"; Relationship = Analysis.Relationship.Internal; ComponentName = ""
          ComponentSource = ""; Repository = ""; Owner = ""; Kind = Analysis.AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = [] }
    let app name kind owner (targets: (string * string) list) : Analysis.App =
        let meta : Analysis.AppDescriptor =
            { Name = name; Description = name; System = "S"; Repository = ""; Owner = owner; Tech = ""; Kind = kind
              Lifecycle = "production"; Tier = "1"; Tags = [] }
        Analysis.App.ofDescriptors
            [ yield Analysis.AppDecl meta
              for (t, w) in targets -> Analysis.Collaborator (collab t w) ]
    let apps =
        [ app "Core" Analysis.AppKind.Api "T1" []
          app "Producer" Analysis.AppKind.Worker "T2" [ "Core", "Read"; "Events", "Publishes order events" ]
          app "Events" Analysis.AppKind.Queue "T2" []
          app "Consumer" Analysis.AppKind.Worker "T3" [ "Events", "Consumes order events" ] ]
    let index = Index.ofGraph (Graph.ofApps Detail.Members apps) []
    let run args = McpTools.run index "impact" args
    let plain = run """{"name":"Core"}"""
    Assert.False(plain.IsError, plain.Text)
    Assert.Contains("(dependency reading; with events: ", plain.Text)
    let last (r: McpTools.ToolResult) = r.Text.Split('\n') |> Array.last
    let events = run """{"name":"Core","throughEvents":true}"""
    Assert.Contains("(with events; dependency reading: ", last events)
    Assert.DoesNotContain("same", last plain)
    Assert.StartsWith("Complete: 1 app, 1 team (dependency reading;", last plain)
    Assert.Equal("Complete: 2 apps, 2 teams (with events; dependency reading: 1 app, 1 team)", last events)
    Assert.Equal("Complete: 1 app, 1 team (dependency reading; with events: 2 apps, 2 teams)", last plain)

[<Fact>]
let ``impact of a system and of a name that is not an app or system`` () =
    Assert.Contains("Complete:", ok "impact" """{"name":"Billing","entity":"system"}""")
    let text = err "impact" """{"name":"CardGateway"}"""
    Assert.StartsWith("No match for 'CardGateway'.", text)
    Assert.Contains("Ambiguous", err "impact" """{"name":"Gateway"}""")

[<Fact>]
let ``a ranking from the host is used by find`` () =
    let rank (_: string list) =
        Some [ QueryFixture.appId ix.Value "Shipping" "Dispatch"; QueryFixture.appId ix.Value "Billing" "PaymentsApi" ]
    let r = McpTools.runWith rank ix.Value "find" """{"terms":"api","entity":"app"}"""
    let rows = r.Text.Split('\n') |> Array.filter (fun l -> l.Contains "  app  ")
    Assert.Contains("Dispatch", rows[0])


[<Fact>]
let ``a long list of candidates is capped`` () =
    // a shop with 20 apps called Worker1..Worker20
    let apps =
        [ for i in 1 .. 20 ->
            let meta : Analysis.AppDescriptor =
                { Name = $"Worker{i}"; Description = ""; System = "S"; Repository = ""; Owner = "T"; Tech = ""
                  Kind = Analysis.AppKind.Worker; Lifecycle = "production"; Tier = "1"; Tags = [] }
            Analysis.App.ofDescriptors [ Analysis.AppDecl meta ] ]
    let index = Index.ofGraph (Graph.ofApps Detail.Members apps) []
    let r = McpTools.run index "show" """{"name":"Worker"}"""
    Assert.True(r.IsError)
    Assert.Contains("matches 20.", r.Text)
    Assert.Contains("... 8 more", r.Text)
    Assert.Equal(14, lines r.Text |> List.length)

[<Fact>]
let ``show accepts an id without its kind prefix`` () =
    let id = QueryFixture.appId ix.Value "Billing" "PaymentsApi"
    let bareId = id.Substring(id.IndexOf ':' + 1)
    let withPrefix = ok "show" $"""{{"name":"{id}","entity":"app"}}"""
    let without = ok "show" $"""{{"name":"{bareId}","entity":"app"}}"""
    Assert.Contains("PaymentsApi", without)
    Assert.DoesNotContain("No app", without)
    Assert.StartsWith($"Resolved '{bareId}' to app", without)
    Assert.EndsWith(withPrefix, without.Replace("\r", ""))

[<Fact>]
let ``app is a type filter and the errors say so and what to use instead`` () =
    let entity = err "find" """{"entity":"app","app":"Billing"}"""
    Assert.Contains("entity=app does not take 'app'", entity)
    Assert.Contains("not an app name filter", entity)
    Assert.Contains("system=<System>", entity)
    let combo = err "find" """{"app":"Billing","appKind":"Worker"}"""
    Assert.Contains("No kind takes all of these filters together: appKind, app.", combo)
    Assert.Contains("find terms=<name> entity=app", combo)
    // terms plus filters no kind shares matches nothing; the hint follows
    Assert.Contains("not an app name filter", ok "find" """{"terms":"Billing","app":"Billing","appKind":"Worker"}""")
    // a filter combination with no app involved keeps the plain message
    Assert.DoesNotContain("app name", err "find" """{"entity":"owner","tier":"1"}""")

[<Fact>]
let ``the app property says it filters types`` () =
    let find = McpTools.tools |> List.find (fun t -> t.Name = "find")
    Assert.Contains("Types only", find.InputSchema)
    Assert.Contains("Not an app-name filter", find.InputSchema)

[<Fact>]
let ``an id slug typed as the system gets the closest app as a suggestion`` () =
    let e = err "relations" """{"name":"billing_payments/PaymentsApi"}"""
    Assert.Contains("Did you mean:", e)
    Assert.Contains("Billing/PaymentsApi", e)

[<Fact>]
let ``relations takes any depth and all, which follows the chain to its end`` () =
    let all = ok "relations" """{"name":"PaymentsApi","entity":"app","direction":"uses","depth":"all"}"""
    let deep = ok "relations" """{"name":"PaymentsApi","entity":"app","direction":"uses","depth":9}"""
    Assert.Contains("Complete at depth all:", all)
    Assert.Contains("Complete at depth 9:", deep)
    Assert.Equal<string list>(lines all |> List.filter (fun l -> l.Contains "->"), lines deep |> List.filter (fun l -> l.Contains "->"))

// ---------------------------------------------------------------- sort, descending and the unplaced code (ADR038)

let private metrics = lazy (MetricsFixture.build ())

let private runOn (index: Index.Index) tool (args: string) = McpTools.run index tool args

let private okOn index tool args =
    let r = runOn index tool args
    Assert.False(r.IsError, r.Text)
    r.Text

let private errOn index tool args =
    let r = runOn index tool args
    Assert.True(r.IsError, r.Text)
    r.Text

let private appOrder (text: string) =
    lines text |> List.filter (fun l -> l.Contains "  app  ") |> List.map (fun l -> (l.Split("  app  ")[1]).Split(' ')[0])

[<Fact>]
let ``the find schema lists the sort keys and descending`` () =
    let find = McpTools.tools |> List.find (fun t -> t.Name = "find")
    let props = match Index.Json.prop "properties" (schema find) with Some p -> p | None -> failwith "no properties"
    let sort = (Index.Json.prop "sort" props).Value
    match Index.Json.prop "enum" sort with
    | Some (JsonValue.Array xs) ->
        Assert.Equal<string list>(Query.SortKey.names, xs |> Array.toList |> List.map (fun x -> match x with JsonValue.String s -> s | _ -> ""))
    | _ -> failwith "no enum"
    Assert.Equal("boolean", Index.Json.getStr "type" (Index.Json.prop "descending" props).Value)
    Assert.Contains("sort", find.Description)

[<Fact>]
let ``find with sort lists the highest first, descending false the lowest, and the unmeasured last`` () =
    let text = okOn metrics.Value "find" """{"entity":"app","sort":"density"}"""
    Assert.Equal<string list>([ "Echo"; "Bravo"; "Alpha"; "Charlie"; "Delta"; "Foxtrot" ], appOrder text)
    Assert.Contains("cog/100 40.0 worst 12 types 1", text)
    let asc = okOn metrics.Value "find" """{"entity":"app","sort":"density","descending":false}"""
    Assert.Equal<string list>([ "Alpha"; "Charlie"; "Bravo"; "Echo"; "Delta"; "Foxtrot" ], appOrder asc)
    let limited = okOn metrics.Value "find" """{"entity":"app","sort":"size","limit":2}"""
    Assert.Equal<string list>([ "Charlie"; "Alpha" ], appOrder limited)
    Assert.Contains("2 shown of 6", limited)

[<Fact>]
let ``find with terms and sort replaces the ranking, across kinds`` () =
    let text = okOn metrics.Value "find" """{"terms":"shop","sort":"size"}"""
    Assert.Equal<string list>([ "Charlie"; "Alpha"; "Echo"; "Bravo"; "Delta"; "Foxtrot" ], appOrder text)

[<Fact>]
let ``a sort the entity lacks, an unknown sort and descending alone are errors`` () =
    Assert.Equal("entity=owner does not take sort=density. Its sort keys: name.", errOn metrics.Value "find" """{"entity":"owner","sort":"density"}""")
    Assert.Contains("entity=type does not take sort=types. Its sort keys: name, worst, size.", errOn metrics.Value "find" """{"entity":"type","app":"Shop/Alpha","sort":"types"}""")
    Assert.Equal("Invalid sort 'weight'. Valid: name, density, density-cc, worst, size, types, annotated.", errOn metrics.Value "find" """{"entity":"app","sort":"weight"}""")
    Assert.Equal("Argument 'descending' needs 'sort'.", errOn metrics.Value "find" """{"entity":"app","descending":true}""")
    Assert.Contains("Argument 'descending' must be true or false", errOn metrics.Value "find" """{"entity":"app","sort":"size","descending":"up"}""")

[<Fact>]
let ``the system listing states the unplaced code`` () =
    let text = okOn (MetricsFixture.buildUnplaced ()) "find" """{"entity":"system"}"""
    Assert.Contains("unplaced: 1 type, 8 lines of code (in shared projects no app reaches)", text)
    Assert.DoesNotContain("unplaced", okOn metrics.Value "find" """{"entity":"system"}""")
    Assert.DoesNotContain("unplaced", ok "find" """{"entity":"system"}""")
