module EdgesTests

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open Xunit

// ADR032: `--edges` on `app ls` and `edges` on the MCP `find` add the names each app uses, the same set `app uses` lists.
//
//   Shop: Events (a broker app), Pub (publishes to Events), Sub (consumes from Events and calls Api and the external
//         system Stripe), Api (used by the person Customer), Loner (nothing at all).

let private collab (name: string) (system: string) (interaction: Interaction) (direction: Direction) (user: bool) : CollaboratorDescriptor =
    { Direction = direction; Interaction = interaction; Tech = ""; Protocol = ""; DataDescription = "x"; Description = "x"
      Name = name; System = system; Relationship = Relationship.Internal; ComponentName = "C"
      ComponentSource = "C.cs"; Repository = ""; Owner = ""; Kind = (if user then AppKind.Person else AppKind.Unspecified)
      User = user; App = ""; Tags = []; Responsibilities = [] }

let private app name owner (collabs: CollaboratorDescriptor list) : App =
    let meta : AppDescriptor =
        { Name = name; Description = name; System = "Shop"; Repository = ""; Owner = owner; Tech = ""; Kind = AppKind.Unspecified
          Lifecycle = ""; Tier = ""; Tags = [] }
    App.ofDescriptors [ yield AppDecl meta; for c in collabs -> Collaborator c ]

let private index =
    lazy
        (let apps =
            [ app "Events" "Blue" []
              app "Pub" "Blue" [ collab "Events" "Shop" Interaction.Publishes Direction.Downstream false ]
              app "Sub" "Red" [ collab "Events" "Shop" Interaction.Consumes Direction.Upstream false
                                collab "Api" "Shop" Interaction.Unspecified Direction.Downstream false
                                collab "Stripe" "Stripe" Interaction.Unspecified Direction.Downstream false ]
              app "Api" "Red" [ collab "Customer" "" Interaction.Unspecified Direction.Upstream true ]
              app "Loner" "Red" [] ]
         Index.ofGraph (Graph.ofApps Detail.Apps apps) [])

let private edges = { Query.Filters.empty with Edges = true }

let private page (noun: Resolve.Noun) (f: Query.Filters) =
    match Query.ls index.Value noun { Query.ListOptions.empty with Filters = f } with
    | Ok p -> p
    | Error e -> failwith e

let private usesOf (r: Query.Row) =
    let ref : Resolve.Ref = { Kind = r.Kind; Id = r.Id; Name = r.Name; Qualified = r.Qualified; System = r.System; App = r.App }
    match Query.relation index.Value Index.Out ref Query.RelationOptions.defaults with
    | Some rel -> rel.Branches |> List.map (fun b -> b.Entity.Name) |> List.distinct |> List.sort
    | None -> failwith $"no relation for {r.Name}"

[<Fact>]
let ``Edges equal what app uses lists for every app`` () =
    for r in (page Resolve.Noun.App edges).Rows do
        Assert.Equal<string list>(usesOf r, r.UsesNames.Value |> List.sort)
        Assert.Equal(r.UsesNames.Value.Length, r.Connections.Value.Uses)

[<Fact>]
let ``Edges name brokers and systems, and leave users out`` () =
    let by name = (page Resolve.Noun.App edges).Rows |> List.find (fun r -> r.Name = name)
    Assert.Equal<string list>([ "Api"; "Events"; "Stripe" ], (by "Sub").UsesNames.Value)
    Assert.Equal<string list>([ "Events" ], (by "Pub").UsesNames.Value)
    Assert.Equal<string list>([], (by "Api").UsesNames.Value)
    Assert.Equal<string list>([], (by "Loner").UsesNames.Value)

[<Fact>]
let ``Without edges the rows carry no names`` () =
    for r in (page Resolve.Noun.App Query.Filters.empty).Rows do Assert.True(r.UsesNames.IsNone)

[<Fact>]
let ``Edges combine with the filters`` () =
    let red = (page Resolve.Noun.App { edges with Owners = [ "Red" ] }).Rows
    Assert.Equal<string list>([ "Api"; "Loner"; "Sub" ], red |> List.map (_.Name))
    Assert.True(red |> List.forall (fun r -> r.UsesNames.IsSome))
    let leaves = (page Resolve.Noun.App { edges with NoUses = true }).Rows
    Assert.True(leaves |> List.forall (fun r -> r.UsesNames = Some []))

[<Fact>]
let ``Edges are rejected on the other nouns`` () =
    for noun in [ Resolve.Noun.System; Resolve.Noun.Owner; Resolve.Noun.Type ] do
        match Query.ls index.Value noun { Query.ListOptions.empty with Filters = edges } with
        | Error e -> Assert.Contains("does not have --edges", e)
        | Ok _ -> failwith "expected an error"

[<Fact>]
let ``The three renderers show the edges`` () =
    let p = page Resolve.Noun.App edges
    let compact = QueryText.Compact.ls p
    let sub = compact.Split('\n') |> Array.find (fun l -> l.Contains "  Sub")
    Assert.EndsWith(" -> Api, Events, Stripe", sub)
    Assert.Contains("Loner uses 0 used-by 0 users 0 — Loner -> (nothing)", compact)
    let text = QueryText.Human.ls QueryText.Human.defaults p
    Assert.Contains("-> Api, Events, Stripe", text)
    let json = QueryText.Json.ls p |> fun j -> j.Replace(" ", "").Replace("\n", "")
    Assert.Contains("\"usesNames\":[\"Api\",\"Events\",\"Stripe\"]", json)
    Assert.Contains("\"usesNames\":[]", json)
    let plain = QueryText.Json.ls (page Resolve.Noun.App Query.Filters.empty)
    Assert.DoesNotContain("usesNames", plain)

[<Theory>]
[<InlineData("true")>]
[<InlineData("\"true\"")>]
let ``MCP find takes edges as a boolean or a string`` (value: string) =
    let r = McpTools.run index.Value "find" ("{\"entity\":\"app\",\"edges\":" + value + "}")
    Assert.False(r.IsError, r.Text)
    Assert.Contains("-> Api, Events, Stripe", r.Text)
    Assert.Contains("-> (nothing)", r.Text)

[<Fact>]
let ``MCP find edges without an entity lists apps, and is rejected for other entities`` () =
    let r = McpTools.run index.Value "find" "{\"edges\":true}"
    Assert.False(r.IsError, r.Text)
    Assert.Contains("-> Api, Events, Stripe", r.Text)
    let bad = McpTools.run index.Value "find" "{\"entity\":\"system\",\"edges\":true}"
    Assert.True(bad.IsError)
    Assert.Contains("does not take 'edges'", bad.Text)
    let off = McpTools.run index.Value "find" "{\"entity\":\"app\",\"edges\":false}"
    Assert.DoesNotContain("->", off.Text)
