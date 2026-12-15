module TagTests

// ADR029: tags on every attribute, carried to describe, the graph, the index, Backstage and Datadog.

open Haya.Core
open Haya.Core.Analysis
open Xunit

let private appDecl name tags : Descriptor =
    AppDecl { Name = name; Description = ""; System = "S"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = tags }

let private resp (cls: string) tags : Descriptor =
    Responsibility { Description = $"{cls} does things"; ComponentName = cls; ComponentSource = $"{cls}.cs"; App = ""; Tags = tags }

let private important (cls: string) tags : Descriptor =
    Important { Description = $"{cls} matters"; ComponentName = cls; ComponentSource = $"{cls}.cs"; App = ""; Tags = tags; Responsibilities = [] }

let private tagged : App =
    App.ofDescriptors
        [ appDecl "Api" [ "payments"; "pci" ]
          resp "Cart" [ "checkout" ]
          important "Cart" [ "legacy" ]
          resp "Plain" [] ]

let private describe format apps =
    Describe.serialize { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Apps; CurrentDirectory = "" } apps

[<Fact>]
let ``normalise trims, lowercases, drops empties and duplicates and sorts`` () =
    Assert.Equal<string list>([ "card"; "pci" ], Tags.normalise [ " PCI "; "card"; "pci"; ""; "  " ])
    Assert.Equal<string list>([], Tags.normalise [])

[<Fact>]
let ``Describe writes tags only when there are some, and they round-trip`` () =
    for format, file in [ DataFormat.Json, "x.json"; DataFormat.Yaml, "x.yaml" ] do
        let text = describe format [ tagged ]
        Assert.Contains("tags", text)
        match Decode.apps file text with
        | Ok [ a ] ->
            Assert.Equal<string list>([ "payments"; "pci" ], a.Info.Value.Tags)
            Assert.Equal<string list>([ "checkout" ], (a.Responsibilities |> List.find (fun r -> r.ComponentName = "Cart")).Tags)
            Assert.Equal<string list>([ "legacy" ], a.Importants.Head.Tags)
            Assert.Empty (a.Responsibilities |> List.find (fun r -> r.ComponentName = "Plain")).Tags
        | other -> failwith $"%A{other}"
    Assert.DoesNotContain("tags", describe DataFormat.Json [ App.ofDescriptors [ appDecl "Api" [] ] ])

[<Fact>]
let ``A describe document from before 0.10 decodes with no tags`` () =
    let doc = """{"apps":[{"collaborators":[],"app":{"name":"A","description":"","system":"S","repository":"","owner":""},"responsibilities":[{"description":"d","componentName":"C","componentSource":"C.cs"}]}],"version":"0.9"}"""
    match Decode.apps "x.json" doc with
    | Ok [ a ] ->
        Assert.Empty a.Info.Value.Tags
        Assert.Empty a.Responsibilities.Head.Tags
    | other -> failwith $"%A{other}"

[<Fact>]
let ``Merging apps of one name unions their tags`` () =
    let one = App.ofDescriptors [ appDecl "Api" [ "a" ] ]
    let two = App.ofDescriptors [ appDecl "Api" [ "b"; "a" ] ]
    match Merge.apps [ one; two ] with
    | [ merged ], _ -> Assert.Equal<string list>([ "a"; "b" ], merged.Info.Value.Tags)
    | other -> failwith $"%A{other}"

[<Fact>]
let ``The graph carries the tags of an app and, over all its attributes, of a class`` () =
    let graph = Graph.ofApps Detail.Components [ tagged ]
    let node = graph.Nodes |> List.find (fun n -> n.Name = "Api")
    Assert.Equal<string list>([ "payments"; "pci" ], node.Tags)
    let cart = node.Components |> List.find (fun c -> c.Name = "Cart")
    Assert.Equal<string list>([ "checkout"; "legacy" ], cart.Tags)
    let json = Graph.ofApps Detail.Components [ tagged ] |> Encode.graph |> Serializer.toJson
    Assert.Contains("\"tags\"", json)
    Assert.Equal("0.11", Encode.GraphVersion)

[<Fact>]
let ``The index filters apps and types by tag, ignoring case, and any of several matches`` () =
    let index = Index.ofGraph (Graph.ofApps Detail.Components [ tagged ]) []
    let names filters noun =
        match Query.ls index noun { Query.ListOptions.empty with Filters = filters } with
        | Ok p -> p.Rows |> List.map (_.Name)
        | Error e -> failwith e
    let f = Query.Filters.empty
    Assert.Equal<string list>([ "Api" ], names { f with Tags = [ "PCI" ] } Resolve.Noun.App)
    Assert.Empty(names { f with Tags = [ "nope" ] } Resolve.Noun.App)
    Assert.Equal<string list>([ "Cart" ], names { f with Tags = [ "legacy"; "nope" ]; Apps = [ "Api" ] } Resolve.Noun.Type)
    // a system has no tags: the filter is rejected, never ignored
    match Query.ls index Resolve.Noun.System { Query.ListOptions.empty with Filters = { f with Tags = [ "pci" ] } } with
    | Error e -> Assert.Contains("--tag", e)
    | Ok _ -> failwith "expected an error"
    let entity = index.Entities |> List.find (fun e -> e.Name = "Cart")
    Assert.Contains("legacy", Index.document index entity)

[<Fact>]
let ``Backstage tags are made to fit its rules`` () =
    Assert.Equal("payments", Backstage.tag "Payments")
    Assert.Equal("card-payments", Backstage.tag "card payments")
    Assert.Equal("a-b", Backstage.tag "a_b")
    Assert.Equal("key:value", Backstage.tag "key:value")
    Assert.Equal("", Backstage.tag "!!!")
    Assert.Equal(63, (Backstage.tag (String.replicate 80 "a")).Length)

[<Fact>]
let ``Backstage and Datadog write the tags of an app and nothing for one without`` () =
    let backstage : BackstageCommand = { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" }
    let datadog : DatadogCommand = { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" }
    let b = Backstage.generateCatalog backstage [ tagged ]
    let d = Datadog.generateCatalog datadog [ tagged ]
    Assert.Contains("tags:", b)
    Assert.Contains("- pci", b)
    Assert.Contains("tags:", d)
    Assert.Contains("- pci", d)
    let plain = App.ofDescriptors [ appDecl "Api" [] ]
    Assert.DoesNotContain("tags:", Backstage.generateCatalog backstage [ plain ])
    Assert.DoesNotContain("tags:", Datadog.generateCatalog datadog [ plain ])
