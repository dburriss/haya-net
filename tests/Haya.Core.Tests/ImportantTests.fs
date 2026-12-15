module ImportantTests

// ADR028: `[Important]` marks a class as an important component, with a short reason.

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open InMemoryAnalysis
open Xunit

let private appDecl name : Descriptor =
    AppDecl { Name = name; Description = ""; System = "S"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }

let private important (cls: string) (app: string) : Descriptor =
    Important { Description = $"{cls} matters"; ComponentName = cls; ComponentSource = $"{cls}.cs"; App = app; Tags = []; Responsibilities = [] }

let private project name descriptors : ProjectContent = { Project = name; Descriptors = descriptors; AppClasses = []; Uses = [] }
let private importantsOf (a: PartitionedApp) = a.App.Importants |> List.map (_.ComponentName)
let private use' (from: string) (``to``: string) : ClassUse = { FromName = from; FromSource = $"{from}.cs"; ToName = ``to``; ToSource = $"{``to``}.cs" }

// ---- Partition ----------------------------------------------------------------------------------------------------

[<Fact>]
let ``Partition: an important class goes to the app it names, and the explicit App is not kept`` () =
    let apps, diagnostics =
        Partition.apps [ project "P" [ appDecl "Web"; appDecl "Jobs"; important "Cache" "Jobs"; important "Router" "Web" ] ] []
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Cache" ], importantsOf apps[0])
    Assert.Equal<string list>([ "Router" ], importantsOf apps[1])
    Assert.All(apps |> List.collect (fun a -> a.App.Importants), fun i -> Assert.Equal("", i.App))

[<Fact>]
let ``Partition: an important class of a project with one app belongs to it`` () =
    let apps, diagnostics = Partition.apps [ project "P" [ appDecl "Api"; important "Cache" "" ] ] []
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Cache" ], importantsOf apps.Head)

[<Fact>]
let ``Partition: an important class that names no app is placed by what reaches it`` () =
    let web : ProjectContent =
        { Project = "P"; Descriptors = [ appDecl "Web"; appDecl "Jobs"; important "Cache" "" ]
          AppClasses = [ { AppName = "Web"; ClassName = "WebApp"; ClassSource = "WebApp.cs" } ]
          Uses = [ use' "WebApp" "Cache" ] }
    let apps, diagnostics = Partition.apps [ web ] []
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Cache" ], importantsOf apps[1])
    Assert.Empty (importantsOf apps[0])

[<Fact>]
let ``Partition: an important class that nothing reaches is left out with a warning`` () =
    let apps, diagnostics = Partition.apps [ project "P" [ appDecl "Web"; appDecl "Jobs"; important "Lost" "" ] ] []
    Assert.Empty (apps |> List.collect importantsOf)
    Assert.Contains(diagnostics, fun d -> not d.IsError && d.Message.Contains "Lost is left out")

// ---- Roslyn -------------------------------------------------------------------------------------------------------

[<Fact>]
let ``Roslyn reads the description and the app of an Important, and the class is a component`` () =
    let source = """
using Haya;
[Important(Description = "Routes requests", App = "Web")]
public class Router { }
"""
    let analysis = analyseWithMembers true Roslyn.ReferenceOptions.none [] source
    let i = analysis.Descriptors |> Descriptor.importants |> List.exactlyOne
    Assert.Equal("Routes requests", i.Description)
    Assert.Equal("Router", i.ComponentName)
    Assert.Equal("Web", i.App)
    Assert.Contains(analysis.Components, fun c -> c.Name = "Router")

[<Fact>]
let ``A derived Important attribute applies its defaults, which the usage site overrides`` () =
    let source = """
using Haya;
[ImportantDefaults(Description = "Core engine", App = "Web")]
public class EngineAttribute : ImportantAttribute { }
[Engine] public class Pricer { }
[Engine(Description = "Other")] public class Taxer { }
"""
    let analysis = analyseWith Roslyn.ReferenceOptions.none [] source
    let is = analysis.Descriptors |> Descriptor.importants
    let pricer = is |> List.find (fun i -> i.ComponentName = "Pricer")
    Assert.Equal("Core engine", pricer.Description)
    Assert.Equal("Web", pricer.App)
    Assert.Equal("Other", (is |> List.find (fun i -> i.ComponentName = "Taxer")).Description)
    // the custom attribute class itself is not an important class
    Assert.DoesNotContain(is, fun i -> i.ComponentName = "EngineAttribute")

// ---- Describe -----------------------------------------------------------------------------------------------------

let private withImportant : App =
    App.ofDescriptors [ appDecl "Api"; important "Cache" "" ]

let private describe format apps =
    Describe.serialize { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Apps; CurrentDirectory = "" } apps

[<Fact>]
let ``Describe writes importants only when there are some, and they round-trip`` () =
    let json = describe DataFormat.Json [ withImportant ]
    Assert.Contains("\"importants\"", json)
    Assert.Contains("\"version\": \"0.16\"", json)
    match Decode.apps "x.json" json with
    | Ok [ a ] -> Assert.Equal<ImportantDescriptor list>(withImportant.Importants, a.Importants)
    | other -> failwith $"%A{other}"
    let yaml = describe DataFormat.Yaml [ withImportant ]
    match Decode.apps "x.yaml" yaml with
    | Ok [ a ] -> Assert.Equal<ImportantDescriptor list>(withImportant.Importants, a.Importants)
    | other -> failwith $"%A{other}"
    Assert.DoesNotContain("importants", describe DataFormat.Json [ App.ofDescriptors [ appDecl "Api" ] ])

[<Fact>]
let ``A describe document from before 0.9 decodes with no importants`` () =
    let doc = """{"apps":[{"collaborators":[],"app":{"name":"A","description":"","system":"S","repository":"","owner":""},"responsibilities":[]}],"version":"0.8"}"""
    match Decode.apps "x.json" doc with
    | Ok [ a ] -> Assert.Empty a.Importants
    | other -> failwith $"%A{other}"

[<Fact>]
let ``Merge keeps the importants of both inputs once`` () =
    let merged, _ = Merge.apps [ withImportant; withImportant ]
    Assert.Equal(1, merged.Head.Importants.Length)

// ---- CRC ----------------------------------------------------------------------------------------------------------

let private crc : CrcCommand = { InputPaths = []; OutputPath = ""; IncludeL1Diagram = false; IncludeL2Diagram = false; CurrentDirectory = "" }

[<Fact>]
let ``Crc lists noteworthy components after the collaborators, and leaves the section out without any`` () =
    let text = Crc.sprintMarkdown crc [ withImportant ]
    Assert.Contains("## Noteworthy components", text)
    Assert.Contains("|Component|Description|", text)
    Assert.Contains("|[Cache](Cache.cs)|Cache matters|", text)
    Assert.True(text.IndexOf "## Collaborators" < text.IndexOf "## Noteworthy components")
    Assert.DoesNotContain("Noteworthy", Crc.sprintMarkdown crc [ App.ofDescriptors [ appDecl "Api" ] ])

[<Fact>]
let ``Crc gives each app of several its own noteworthy components`` () =
    let other = App.ofDescriptors [ appDecl "Jobs" ]
    let text = Crc.sprintMarkdown crc [ withImportant; other ]
    Assert.Equal(1, (text.Split "Noteworthy components").Length - 1)
    Assert.Contains("### Noteworthy components", text)

// ---- Graph, diagram, backstage, datadog ---------------------------------------------------------------------------

let private meta : AppDescriptor = { (App.info withImportant) with System = "Shop" }
let private shopApp : App =
    { withImportant with Info = Some meta
                         Responsibilities = [ { Description = "Takes orders"; ComponentName = "Orders"; ComponentSource = "Orders.cs"; App = ""; Tags = [] } ] }

[<Fact>]
let ``An important class is a component of its app with its description`` () =
    let comps = (Graph.ofApps Detail.Components [ shopApp ]).Nodes |> List.collect (_.Components)
    Assert.Equal<string list>([ "Cache"; "Orders" ], comps |> List.map (_.Name))
    Assert.Equal<string list>([ "Cache matters" ], (comps |> List.find (fun c -> c.Name = "Cache")).Important)
    Assert.Empty (comps |> List.find (fun c -> c.Name = "Orders")).Important
    // not at `--detail apps`
    Assert.Empty ((Graph.ofApps Detail.Apps [ shopApp ]).Nodes |> List.collect (_.Components))

[<Fact>]
let ``A class that is both responsible and important is one component`` () =
    let both = { shopApp with Importants = [ { Description = "Core"; ComponentName = "Orders"; ComponentSource = "Orders.cs"; App = ""; Tags = []; Responsibilities = [] } ] }
    let comps = (Graph.ofApps Detail.Components [ both ]).Nodes |> List.collect (_.Components)
    let c = Assert.Single comps
    Assert.Equal<string list>([ "Core" ], c.Important)
    Assert.Equal<string list>([ "Takes orders" ], c.Responsibilities)

[<Fact>]
let ``The graph document carries important strings and version 0.9`` () =
    let text = Graph.ofApps Detail.Components [ shopApp ] |> Encode.graph |> Serializer.toJson
    Assert.Contains("\"important\"", text)
    Assert.Contains("Cache matters", text)
    Assert.Equal("0.11", Encode.GraphVersion)

[<Fact>]
let ``The component diagram describes an important class by its reason`` () =
    let text = Diagram.sprintMermaidC4L3 Detail.Components [ shopApp ]
    Assert.Contains("\"Cache\", \"C#\", \"Cache matters\")", text)
    Assert.DoesNotContain("Cache matters", Diagram.sprintMermaidC4L2 [ shopApp ])

[<Fact>]
let ``Backstage and datadog do not mention an important class`` () =
    let b = Backstage.generateCatalog { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" } [ shopApp ]
    let d = Datadog.generateCatalog { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" } [ shopApp ]
    Assert.DoesNotContain("Cache", b)
    Assert.DoesNotContain("Cache", d)

// ---- Index --------------------------------------------------------------------------------------------------------

[<Fact>]
let ``The index marks an important type, summarises it by its reason, and is version 0.3`` () =
    let ix = Index.ofGraph (Graph.ofApps Detail.Components [ shopApp ]) []
    let cache = (Index.tryFind ix "t:Cache").Value
    Assert.True cache.Important
    Assert.True cache.Annotated
    Assert.Equal("Cache matters", cache.Summary)
    let orders = (Index.tryFind ix "t:Orders").Value
    Assert.False orders.Important
    Assert.Equal("Takes orders", orders.Summary)
    Assert.Equal("0.9", Index.Version)
    Assert.Contains("\"important\": true", Serializer.toJson (Index.entityJson false cache))
