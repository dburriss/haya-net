module ConnectionTests

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open Xunit

// ADR031: `uses`, `used-by` and `users` counts on app rows (ls, find, MCP find) and the --unused / --no-uses filters.
//
//   Shop: Events (a broker app), Pub (publishes to Events), Sub (consumes from Events and calls Api),
//         Api (used by the person Customer and by Sub), Loner (nothing at all).

let private collab (name: string) (interaction: Interaction) (direction: Direction) (user: bool) : CollaboratorDescriptor =
    { Direction = direction; Interaction = interaction; Tech = ""; Protocol = ""; DataDescription = "x"; Description = "x"
      Name = name; System = (if user then "" else "Shop"); Relationship = Relationship.Internal; ComponentName = "C"
      ComponentSource = "C.cs"; Repository = ""; Owner = ""; Kind = (if user then AppKind.Person else AppKind.Unspecified)
      User = user; App = ""; Tags = []; Responsibilities = [] }

let private app name (collabs: CollaboratorDescriptor list) : App =
    let meta : AppDescriptor =
        { Name = name; Description = name; System = "Shop"; Repository = ""; Owner = "Team"; Tech = ""; Kind = AppKind.Unspecified
          Lifecycle = ""; Tier = ""; Tags = [] }
    App.ofDescriptors [ yield AppDecl meta; for c in collabs -> Collaborator c ]

let private index =
    lazy
        (let apps =
            [ app "Events" []
              app "Pub" [ collab "Events" Interaction.Publishes Direction.Downstream false ]
              app "Sub" [ collab "Events" Interaction.Consumes Direction.Upstream false
                          collab "Api" Interaction.Unspecified Direction.Downstream false ]
              app "Api" [ collab "Customer" Interaction.Unspecified Direction.Upstream true ]
              app "Loner" [] ]
         Index.ofGraph (Graph.ofApps Detail.Apps apps) [])

let private rows (f: Query.Filters) =
    match Query.ls index.Value Resolve.Noun.App { Query.ListOptions.empty with Filters = f } with
    | Ok p -> p.Rows
    | Error e -> failwith e

let private counts (name: string) =
    (rows Query.Filters.empty |> List.find (fun r -> r.Name = name)).Connections.Value
    |> fun c -> c.Uses, c.UsedBy, c.Users

[<Fact>]
let ``A broker is used by its publishers and its consumers, and uses nothing`` () =
    Assert.Equal((0, 2, 0), counts "Events")

[<Fact>]
let ``A publisher and a consumer use the broker`` () =
    Assert.Equal((1, 0, 0), counts "Pub")
    Assert.Equal((2, 0, 0), counts "Sub")

[<Fact>]
let ``Users are counted apart from used-by`` () =
    Assert.Equal((0, 1, 1), counts "Api")

[<Fact>]
let ``An app with nothing has three zeros`` () =
    Assert.Equal((0, 0, 0), counts "Loner")

[<Fact>]
let ``Each count equals what the verb lists, for every app`` () =
    let ix = index.Value
    for row in rows Query.Filters.empty do
        let listed way =
            match Query.relation ix way (Resolve.refOfEntity ix.ById.[row.Id]) Query.RelationOptions.defaults with
            | Some r -> r.Branches |> List.map (_.Entity)
            | None -> failwith "unresolved"
        let c = row.Connections.Value
        let used = listed Index.In
        Assert.Equal(c.Uses, (listed Index.Out).Length)
        Assert.Equal(c.UsedBy, used |> List.filter (fun e -> e.Kind <> Index.User) |> List.length)
        Assert.Equal(c.Users, used |> List.filter (fun e -> e.Kind = Index.User) |> List.length)

[<Fact>]
let ``unused lists the apps nothing depends on, and users do not count as dependents`` () =
    Assert.Equal<string list>([ "Loner"; "Pub"; "Sub" ], rows { Query.Filters.empty with Unused = true } |> List.map (_.Name))

[<Fact>]
let ``no-uses lists the apps that depend on nothing`` () =
    Assert.Equal<string list>([ "Api"; "Events"; "Loner" ], rows { Query.Filters.empty with NoUses = true } |> List.map (_.Name))

[<Fact>]
let ``The two filters together list the isolated apps`` () =
    Assert.Equal<string list>([ "Loner" ], rows { Query.Filters.empty with Unused = true; NoUses = true } |> List.map (_.Name))

[<Fact>]
let ``Only apps carry counts, and the filters are rejected on other nouns`` () =
    let sys = Query.ls index.Value Resolve.Noun.System Query.ListOptions.empty
    match sys with
    | Ok p -> Assert.All(p.Rows, fun r -> Assert.True(r.Connections.IsNone))
    | Error e -> failwith e
    match Query.ls index.Value Resolve.Noun.System { Query.ListOptions.empty with Filters = { Query.Filters.empty with Unused = true } } with
    | Error e -> Assert.Contains("--unused", e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``Compact, text and JSON show the counts`` () =
    let page = match Query.ls index.Value Resolve.Noun.App Query.ListOptions.empty with Ok p -> p | Error e -> failwith e
    let compact = QueryText.Compact.ls page
    Assert.Contains("Api uses 0 used-by 1 users 1", compact)
    Assert.Contains("Events uses 0 used-by 2 users 0", compact)
    let text = QueryText.Human.ls QueryText.Human.defaults page
    Assert.Contains("uses 2 · used-by 0 · users 0", text)
    let json = QueryText.Json.ls page
    Assert.Contains("\"usedBy\": 2", json.Replace("\"usedBy\":2", "\"usedBy\": 2"))

[<Fact>]
let ``MCP find lists with the counts and takes unused and noUses`` () =
    let run args = McpTools.run index.Value "find" args
    let r = run "{\"entity\":\"app\",\"unused\":true}"
    Assert.False(r.IsError, r.Text)
    Assert.Contains("Loner uses 0 used-by 0 users 0", r.Text)
    Assert.DoesNotContain("Events", r.Text)
    let n = run "{\"noUses\":true}"
    Assert.False(n.IsError, n.Text)
    Assert.Contains("Api uses 0 used-by 1 users 1", n.Text)
    let bad = run "{\"entity\":\"system\",\"unused\":true}"
    Assert.True(bad.IsError)
    Assert.Contains("does not take 'unused'", bad.Text)


[<Theory>]
[<InlineData("true")>]
[<InlineData("\"true\"")>]
[<InlineData("\"TRUE\"")>]
[<InlineData("\" true \"")>]
let ``MCP find unused accepts true as a boolean or a string`` (value: string) =
    let r = McpTools.run index.Value "find" ("{\"entity\":\"app\",\"unused\":" + value + "}")
    Assert.False(r.IsError, r.Text)
    Assert.Contains("Loner uses 0 used-by 0 users 0", r.Text)
    Assert.DoesNotContain("Api uses", r.Text)

[<Theory>]
[<InlineData("false")>]
[<InlineData("\"false\"")>]
let ``MCP find unused false gives the unfiltered list`` (value: string) =
    let r = McpTools.run index.Value "find" ("{\"entity\":\"app\",\"unused\":" + value + "}")
    Assert.False(r.IsError, r.Text)
    Assert.Contains("Loner uses 0", r.Text)
    Assert.Contains("Api uses", r.Text)

[<Theory>]
[<InlineData("\"yes\"")>]
[<InlineData("1")>]
let ``MCP find unused refuses other values`` (value: string) =
    let r = McpTools.run index.Value "find" ("{\"entity\":\"app\",\"unused\":" + value + "}")
    Assert.True(r.IsError)
    Assert.Contains("Argument 'unused' must be true or false (got ", r.Text)
    Assert.Contains("(got ", r.Text)

[<Fact>]
let ``MCP find error shows the value it received`` () =
    let r = McpTools.run index.Value "find" "{\"unused\":\"\\\"true\\\"\"}"
    Assert.True(r.IsError)
    Assert.Equal("Argument 'unused' must be true or false (got \"\\\"true\\\"\").", r.Text)
