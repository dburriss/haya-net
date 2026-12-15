module ResponsibilityLinkTests

// A collaborator or an [Important] can name the responsibilities (by text) it is about (describe 0.16, index 0.9).

open Haya.Core
open Haya.Core.Analysis
open Xunit

let private appDecl name : Descriptor =
    AppDecl { Name = name; Description = ""; System = "S"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }

let private resp cls text : Descriptor =
    Responsibility { Description = text; ComponentName = cls; ComponentSource = $"{cls}.cs"; App = ""; Tags = [] }

let private collab cls target (texts: string list) : Descriptor =
    Collaborator
        { Direction = Direction.Downstream; Interaction = Interaction.Unspecified; Tech = ""; Protocol = "HTTPS"; DataDescription = "calls"; Description = ""
          Name = target; System = "S"; Relationship = Relationship.Internal; ComponentName = cls; ComponentSource = $"{cls}.cs"
          Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = texts }

let private important cls (texts: string list) : Descriptor =
    Important { Description = "matters"; ComponentName = cls; ComponentSource = $"{cls}.cs"; App = ""; Tags = []; Responsibilities = texts }

let private project descriptors : ProjectContent = { Project = "P"; Descriptors = descriptors; AppClasses = []; Uses = [] }

let private describe format apps =
    Describe.serialize { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Apps; CurrentDirectory = "" } apps

let private sample =
    App.ofDescriptors
        [ appDecl "Api"
          resp "Orders" "Takes orders"
          collab "Orders" "Billing" [ "Takes orders" ]
          important "Orders" [ "Takes orders" ] ]

[<Fact>]
let ``Describe round-trips the responsibilities of a collaborator and an important, in json and yaml`` () =
    for format in [ DataFormat.Json; DataFormat.Yaml ] do
        let text = describe format [ sample ]
        Assert.Contains("responsibilities", text)
        match Decode.apps (if format = DataFormat.Json then "x.json" else "x.yaml") text with
        | Ok [ a ] ->
            Assert.Equal<string list>([ "Takes orders" ], a.Collaborators.Head.Responsibilities)
            Assert.Equal<string list>([ "Takes orders" ], a.Importants.Head.Responsibilities)
        | other -> failwith $"%A{other}"

[<Fact>]
let ``Describe is at 0.16 and leaves the field out when none are named`` () =
    Assert.Equal("0.16", Describe.Version)
    let plain = App.ofDescriptors [ appDecl "Api"; collab "Orders" "Billing" []; important "Orders" [] ]
    let json = describe DataFormat.Json [ plain ]
    // the app's own `responsibilities` array is there; the collaborator and the important have none
    Assert.Equal(1, json.Split("\"responsibilities\"").Length - 1)

[<Fact>]
let ``A describe document from before 0.16 reads with no responsibilities on a collaborator or an important`` () =
    let doc =
        """{"apps":[{"collaborators":[{"direction":"Downstream","name":"B","system":"S","relationship":"Internal","componentName":"C","componentSource":"C.cs"}],"importants":[{"description":"x","componentName":"C","componentSource":"C.cs"}],"app":{"name":"A","description":"","system":"S","repository":"","owner":""},"responsibilities":[]}],"version":"0.15"}"""
    match Decode.apps "x.json" doc with
    | Ok [ a ] ->
        Assert.Empty a.Collaborators.Head.Responsibilities
        Assert.Empty a.Importants.Head.Responsibilities
    | other -> failwith $"%A{other}"

[<Fact>]
let ``Merge keeps a collaborator with responsibilities`` () =
    let merged, _ = Merge.apps [ sample; sample ]
    Assert.Equal<string list>([ "Takes orders" ], merged.Head.Collaborators.Head.Responsibilities)

let private warnings (diagnostics: Diagnostic list) =
    diagnostics |> List.map (_.Message) |> List.filter (fun m -> m.Contains "links to the responsibility")

[<Fact>]
let ``Partition warns once about a responsibility no app has, for a collaborator and an important`` () =
    let _, diagnostics =
        Partition.apps [ project [ appDecl "Api"; resp "Orders" "Takes orders"; collab "Orders" "Billing" [ "Cancels orders" ]; important "Cache" [ "Cancels orders"; "Takes orders" ] ] ] []
    let ws = warnings diagnostics
    Assert.Equal<string list>(
        [ "Orders links to the responsibility 'Cancels orders', which no app has"
          "Cache links to the responsibility 'Cancels orders', which no app has" ], ws)
    Assert.All(diagnostics |> List.filter (fun d -> d.Message.Contains "links to"), fun d -> Assert.False d.IsError)

[<Fact>]
let ``Partition does not warn when the responsibility exists, ignoring case and surrounding space`` () =
    let _, diagnostics =
        Partition.apps [ project [ appDecl "Api"; resp "Orders" "Takes orders"; collab "Orders" "Billing" [ "  TAKES ORDERS " ] ] ] []
    Assert.Empty (warnings diagnostics)

[<Fact>]
let ``The graph carries the texts on an edge, per class, and on an important component`` () =
    let apps =
        [ App.ofDescriptors [ appDecl "Api"; resp "Orders" "Takes orders"; resp "Search" "Finds"; collab "Orders" "Billing" [ "Takes orders" ]
                              collab "Search" "Billing" [ "Finds" ]; important "Orders" [ "Takes orders" ] ] ]
    let graph = Graph.ofApps Detail.Components apps
    let edge = graph.Edges |> List.find (fun e -> e.To.EndsWith "billing" || e.To.ToLowerInvariant().Contains "billing")
    Assert.Equal<string list>([ "Takes orders" ], edge.Responsibilities |> List.filter ((=) "Takes orders"))
    let comp = graph.Nodes |> List.collect (_.Components) |> List.find (fun c -> c.Name = "Orders")
    Assert.Equal<string list>([ "Takes orders" ], comp.NoteworthyFor)

[<Fact>]
let ``The index keeps the responsibilities on app and class links, each class with its own, and survives persistence`` () =
    let apps =
        [ App.ofDescriptors [ appDecl "Api"; resp "Orders" "Takes orders"; resp "Search" "Finds"; collab "Orders" "Billing" [ "Takes orders" ]
                              collab "Search" "Billing" [ "Finds" ]; important "Orders" [ "Takes orders" ] ] ]
    let check (index: Index.Index) =
        let collaborates = index.Links |> List.filter (fun l -> l.Kind = Index.Collaborates)
        let idOf (name: string) = (index.Entities |> List.find (fun e -> e.Kind = Index.Type && e.Name = name)).Id
        let byFrom (name: string) = collaborates |> List.filter (fun l -> l.From = idOf name)
        Assert.Equal<string list>([ "Takes orders" ], (byFrom "Orders").Head.Responsibilities)
        Assert.Equal<string list>([ "Finds" ], (byFrom "Search").Head.Responsibilities)
        let appLevel = collaborates |> List.filter (fun l -> l.From = "app:s__api" || l.From.StartsWith "app:")
        Assert.Equal<string list>([ "Finds"; "Takes orders" ], appLevel |> List.collect (_.Responsibilities) |> List.distinct |> List.sort)
        let orders = index.Entities |> List.find (fun e -> e.Kind = Index.Type && e.Name = "Orders")
        Assert.Equal<string list>([ "Takes orders" ], orders.NoteworthyFor)
    check (Index.ofGraph (Graph.ofApps Detail.Members apps) [])
    let p = Index.persist "t" [] "lexical" apps []
    match Index.decode (Index.encode p) with
    | Error e -> failwith e
    | Ok back ->
        let rebuilt = Index.apps back |> Result.defaultWith failwith
        check (Index.ofGraph (Graph.ofApps Detail.Members rebuilt) [])
