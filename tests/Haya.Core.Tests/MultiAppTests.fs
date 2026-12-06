module MultiAppTests

// ADR027: `App` on a class, several apps in one solution, and which app a class belongs to.

#nowarn "44"

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open InMemoryAnalysis
open Xunit

// ---- Partition, on descriptors ------------------------------------------------------------------------------------

let private appDecl name : Descriptor =
    AppDecl { Name = name; Description = ""; System = "S"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = "" }

let private resp (cls: string) (app: string) : Descriptor =
    Responsibility { Description = $"{cls} work"; ComponentName = cls; ComponentSource = $"{cls}.cs"; App = app }

let private collab (cls: string) (app: string) : Descriptor =
    Collaborator
        { Direction = Direction.Downstream; Tech = ""; Protocol = ""; DataDescription = ""; Description = ""
          Name = "Other"; System = "S"; Relationship = Relationship.Internal; ComponentName = cls; ComponentSource = $"{cls}.cs"
          Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = app }

let private project name descriptors : ProjectContent = { Project = name; Descriptors = descriptors }

let private names (apps: PartitionedApp list) = apps |> List.map (fun a -> (App.info a.App).Name)
let private classes (a: PartitionedApp) = (a.App.Responsibilities |> List.map (_.ComponentName)) @ (a.App.Collaborators |> List.map (_.ComponentName))

[<Fact>]
let ``Partition: a project with one app puts all its classes in it`` () =
    let apps, diagnostics = Partition.apps [ project "Api" [ appDecl "Api"; resp "A" ""; collab "B" "" ] ] []
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Api" ], names apps)
    Assert.Equal<string list>([ "A"; "B" ], classes apps.Head)

[<Fact>]
let ``Partition: each project declares its own app`` () =
    let apps, diagnostics =
        Partition.apps [ project "Worker" [ appDecl "Worker"; resp "W" "" ]; project "Api" [ appDecl "Api"; resp "A" "" ] ] []
    Assert.Empty diagnostics
    // ordered by name, not by the order the projects were found in
    Assert.Equal<string list>([ "Api"; "Worker" ], names apps)
    Assert.Equal<string list>([ "A" ], classes apps[0])
    Assert.Equal<string list>([ "W" ], classes apps[1])
    Assert.Equal<string list>([ "Api" ], apps[0].Projects)

[<Fact>]
let ``Partition: an explicit app places a class in another app, in this project or another`` () =
    let apps, diagnostics =
        Partition.apps
            [ project "Api" [ appDecl "Api"; resp "A" ""; resp "Recorder" "Worker" ]
              project "Worker" [ appDecl "Worker"; resp "W" "" ] ] []
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "A" ], classes apps[0])
    Assert.Equal<string list>([ "Recorder"; "W" ], classes apps[1] |> List.sort)
    // the explicit name has done its work and is not kept
    Assert.All(apps |> List.collect (fun a -> a.App.Responsibilities), fun r -> Assert.Equal("", r.App))

[<Fact>]
let ``Partition: a project with several apps needs a name, an unplaced class is a warning and is left out`` () =
    let apps, diagnostics =
        Partition.apps [ project "Both" [ appDecl "Api"; appDecl "Worker"; resp "A" "Api"; resp "Lost" "" ] ] []
    Assert.Equal<string list>([ "A" ], apps |> List.collect classes)
    let d = Assert.Single diagnostics
    Assert.False d.IsError
    Assert.Contains("Lost is left out", d.Message)
    Assert.Contains("declares several apps ('Api', 'Worker')", d.Message)

[<Fact>]
let ``Partition: a name that is not declared is a warning and the class stays with its project's app`` () =
    let apps, diagnostics = Partition.apps [ project "Api" [ appDecl "Api"; resp "A" "Nowhere" ] ] []
    Assert.Equal<string list>([ "A" ], apps |> List.collect classes)
    let d = Assert.Single diagnostics
    Assert.False d.IsError
    Assert.Contains("names the app 'Nowhere', which is not declared", d.Message)

[<Fact>]
let ``Partition: two apps with the same name are an error, in one project or two`` () =
    let _, twice = Partition.apps [ project "Api" [ appDecl "Api"; appDecl "api" ] ] []
    Assert.Equal<string list>([ "The app 'api' is declared twice in Api" ], twice |> List.filter (_.IsError) |> List.map (_.Message))
    let apps, two = Partition.apps [ project "One" [ appDecl "Api"; resp "A" "" ]; project "Two" [ appDecl "Api"; resp "B" "" ] ] []
    Assert.Equal<string list>([ "The app 'Api' is declared in One and in Two" ], two |> List.filter (_.IsError) |> List.map (_.Message))
    // the first declaration is the app
    Assert.Equal<string list>([ "Api" ], names apps)

[<Fact>]
let ``Partition: with no app declared everything is one app with no details`` () =
    let apps, diagnostics = Partition.apps [ project "One" [ resp "A" "" ]; project "Two" [ collab "B" "" ] ] []
    Assert.Empty diagnostics
    let only = Assert.Single apps
    Assert.True only.App.Info.IsNone
    Assert.Equal<string list>([ "A"; "B" ], classes only)

[<Fact>]
let ``Partition: a project with no app joins the only app of the solution`` () =
    let apps, diagnostics = Partition.apps [ project "Api" [ appDecl "Api"; resp "A" "" ]; project "Lib" [ collab "L" "" ] ] []
    Assert.Empty diagnostics
    let only = Assert.Single apps
    Assert.Equal<string list>([ "A"; "L" ], classes only)
    Assert.Equal<string list>([ "Api"; "Lib" ], only.Projects)

[<Fact>]
let ``Partition: a project with no app, in a solution with several, needs a name`` () =
    let apps, diagnostics =
        Partition.apps [ project "Api" [ appDecl "Api" ]; project "Worker" [ appDecl "Worker" ]; project "Lib" [ resp "L" ""; resp "M" "Worker" ] ] []
    Assert.Equal<string list>([ "M" ], apps |> List.collect classes)
    let d = Assert.Single diagnostics
    Assert.Contains("L is left out: Lib declares no app and the solution has several ('Api', 'Worker')", d.Message)

let private component' name source (uses: (string * string) list) : ComponentDetail =
    { Name = name; Source = source; Constructors = []; Members = []
      Dependencies = uses |> List.map (fun (n, s) -> { Name = n; Source = s; Via = [] }) }

[<Fact>]
let ``Partition: a component goes with its class, and a dependency on another app's class is dropped`` () =
    let apps, _ =
        Partition.apps
            [ project "Api" [ appDecl "Api"; resp "A" ""; resp "A2" "" ]; project "Worker" [ appDecl "Worker"; resp "W" "" ] ]
            [ component' "A" "A.cs" [ "W", "W.cs"; "A2", "A2.cs" ]; component' "A2" "A2.cs" []; component' "W" "W.cs" [] ]
    let api = apps[0].App.Components
    Assert.Equal<string list>([ "A"; "A2" ], api |> List.map (_.Name))
    Assert.Equal<string list>([ "A2" ], api[0].Dependencies |> List.map (_.Name))
    Assert.Equal<string list>([ "W" ], apps[1].App.Components |> List.map (_.Name))

// ---- Roslyn: App on a class, several projects ---------------------------------------------------------------------

let private apiSource = """
using Haya;
[App(Name = "Api", System = "Shop", Kind = AppKind.Api)]
public class ApiApp { }
[Responsibility(Description = "Serves")]
public class Serve { }
[Responsibility(Description = "Records for the worker", App = "Worker")]
public class Recorder { }
"""

let private workerSource = """
using Haya;
[assembly: App(Name = "Worker", System = "Shop", Kind = AppKind.Worker)]
[Responsibility(Description = "Works")]
[Collaborator(Name = "Mail", System = "Email", Relationship = Relationship.External)]
public class Work { }
"""

[<Fact>]
let ``App on a class is found, and the class is not a component`` () =
    let analysis = analyseProjects true [ "Api", apiSource ]
    let app = analysis.Descriptors |> Descriptor.apps |> List.exactlyOne
    Assert.Equal("Api", app.Name)
    Assert.Equal(AppKind.Api, app.Kind)
    // `ApiApp` carries only `[App]`: it is no component, whether collected for the members or drawn from the descriptors
    Assert.DoesNotContain(analysis.Components, fun c -> c.Name = "ApiApp")
    let apps, _ = Partition.apps analysis.Projects analysis.Components
    let graph = Graph.ofApps Detail.Components (apps |> List.map (_.App))
    Assert.DoesNotContain(graph.Nodes |> List.collect (_.Components), fun c -> c.Name = "ApiApp")

[<Fact>]
let ``Two projects are two apps, an assembly-level App and a class-level one side by side`` () =
    let analysis = analyseProjects true [ "Api", apiSource; "Worker", workerSource ]
    let apps, diagnostics = Partition.apps analysis.Projects analysis.Components
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Api"; "Worker" ], names apps)
    // `Recorder` is in the Api project but names the Worker
    Assert.Equal<string list>([ "Serve" ], apps[0].App.Responsibilities |> List.map (_.ComponentName))
    Assert.Equal<string list>([ "Recorder"; "Work" ], apps[1].App.Responsibilities |> List.map (_.ComponentName) |> List.sort)
    Assert.Equal<string list>([ "Mail" ], apps[1].App.Collaborators |> List.map (_.Name))
    Assert.Equal<string list>([ "Recorder"; "Work" ], apps[1].App.Components |> List.map (_.Name) |> List.sort)

[<Fact>]
let ``A class that names no app in a project with two is reported`` () =
    let source = """
using Haya;
[App(Name = "A")] public class AppA { }
[App(Name = "B")] public class AppB { }
[Responsibility(Description = "x")] public class Lost { }
"""
    let analysis = analyseProjects false [ "Both", source ]
    let apps, diagnostics = Partition.apps analysis.Projects analysis.Components
    Assert.Equal<string list>([ "A"; "B" ], names apps)
    Assert.Contains(diagnostics, fun d -> not d.IsError && d.Message.Contains "Lost is left out")

[<Fact>]
let ``The deprecated Meta on the assembly is still an app`` () =
    let analysis = analyseProjects false [ "Old", "using Haya;\n[assembly: Meta(AppName = \"Legacy\")]\n[Responsibility(Description = \"x\")] public class X { }" ]
    let apps, diagnostics = Partition.apps analysis.Projects analysis.Components
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Legacy" ], names apps)

// ---- The example solution has two apps -----------------------------------------------------------------------------

[<Fact>]
let ``The example solution has two apps, the second in its own project`` () =
    let apps = DescriptorTests.solutionApps
    Assert.Equal<string list>([ "PaymentsApi"; "ReceiptWorker" ], apps |> List.map (fun a -> (App.info a).Name))
    let worker = apps[1]
    // `ReceiptRecorder` is in the Example project and names the worker with `App =`
    Assert.Equal<string list>([ "ReceiptRecorder"; "ReceiptSender" ], worker.Responsibilities |> List.map (_.ComponentName) |> List.sort)
    Assert.DoesNotContain(apps[0].Responsibilities, fun r -> r.ComponentName = "ReceiptRecorder")

[<Fact>]
let ``The example's apps describe, draw and list as separate apps`` () =
    let apps = DescriptorTests.solutionApps |> List.map (App.withLanguage Language.DotNet)
    let cmd : DescribeCommand = { InputPaths = []; OutputPath = ""; Format = DataFormat.Json; Detail = Detail.Apps; CurrentDirectory = "" }
    let json = Describe.serialize cmd apps
    let decoded = Decode.apps "x.json" json |> function Ok a -> a | Error e -> failwith e
    Assert.Equal<string list>([ "PaymentsApi"; "ReceiptWorker" ], decoded |> List.map (fun a -> (App.info a).Name))
    let diagram = Diagram.sprintMermaidC4L2 apps
    Assert.Contains("\"PaymentsApi\"", diagram)
    Assert.Contains("\"ReceiptWorker\"", diagram)
    // PaymentsApi publishes to the worker in the same solution
    Assert.Contains("Payment completed", diagram)

// ---- The monorepo example: several apps in one project ---------------------------------------------------------------

/// The monorepo example solution: one project, three apps, every class naming its app with `App =`.
let private monorepo =
    task {
        let! sln = "../../../../../examples/monorepo/dotnet/Monorepo.sln" |> Roslyn.openSolutionWith [ "Configuration", DescriptorTests.configuration ]
        return! sln |> Descriptors.getAnalysisWithOptions { Members = true; TypeGraph = false } Roslyn.ReferenceOptions.none "" Descriptors.attributeNames
    } |> Async.AwaitTask |> Async.RunSynchronously

let private monorepoApps, private monorepoDiagnostics = Partition.apps monorepo.Projects monorepo.Components

let private monorepoApp (name: string) =
    monorepoApps |> List.find (fun a -> (App.info a.App).Name = name)

let private responsibilitiesOf (a: PartitionedApp) = a.App.Responsibilities |> List.map (_.ComponentName)
let private componentsOf (a: PartitionedApp) = a.App.Components |> List.map (_.Name)

[<Fact>]
let ``Monorepo: one project holds three apps and nothing is left out`` () =
    Assert.Equal(1, monorepo.Projects.Length)
    Assert.Empty monorepoDiagnostics
    Assert.Equal<string list>([ "AdminPortal"; "OrderWorker"; "StorefrontApi" ], names monorepoApps)
    let kinds = monorepoApps |> List.map (fun a -> (App.info a.App).Kind)
    Assert.Equal<AppKind list>([ AppKind.WebApp; AppKind.Worker; AppKind.Api ], kinds)

[<Fact>]
let ``Monorepo: each class is in the app its attribute names`` () =
    Assert.Equal<string list>([ "AuditLog"; "BasketController"; "CheckoutService" ], responsibilitiesOf (monorepoApp "StorefrontApi"))
    Assert.Equal<string list>([ "ShipmentBooker" ], responsibilitiesOf (monorepoApp "OrderWorker"))
    Assert.Equal<string list>([ "RefundsPage"; "AuditLog" ], responsibilitiesOf (monorepoApp "AdminPortal"))
    let collaborators (name: string) = (monorepoApp name).App.Collaborators |> List.map (_.Name)
    Assert.Equal<string list>([ "Parcel Carrier" ], collaborators "OrderWorker")
    // the order is the order of the source (file path, then position), not the order the file system listed the files in:
    // AdminPortal.cs comes before RefundsPage.cs, though a directory listing may give them the other way round
    Assert.Equal<string list>([ "Support Agent"; "StorefrontApi" ], collaborators "AdminPortal")
    Assert.Equal<string list>([ "Shopper App"; "Payment Provider"; "OrderWorker"; "Customer" ], collaborators "StorefrontApi")
    // the explicit name has done its work and is not kept
    Assert.All(monorepoApps |> List.collect (fun a -> a.App.Collaborators), fun c -> Assert.Equal("", c.App))

[<Fact>]
let ``Monorepo: users of each kind attach to the app they name`` () =
    let user (app: string) (name: string) = (monorepoApp app).App.Collaborators |> List.find (fun c -> c.Name = name)
    let customer = user "StorefrontApi" "Customer"
    Assert.True customer.User
    Assert.Equal(AppKind.Person, customer.Kind)
    Assert.Equal(Relationship.External, customer.Relationship)
    // on the class that carries `[App]`, so it attaches to the app as a whole
    Assert.Equal("", customer.ComponentName)
    let shopper = user "StorefrontApi" "Shopper App"
    Assert.True shopper.User
    Assert.Equal(AppKind.MobileApp, shopper.Kind)
    Assert.Equal("BasketController", shopper.ComponentName)
    let agent = user "AdminPortal" "Support Agent"
    Assert.True agent.User
    Assert.Equal(AppKind.Agent, agent.Kind)
    Assert.Equal(Relationship.Internal, agent.Relationship)
    Assert.Equal(Direction.Upstream, agent.Direction)

[<Fact>]
let ``Monorepo: a class that names two apps is a component of both, with a responsibility each`` () =
    let described (app: string) =
        (monorepoApp app).App.Responsibilities |> List.find (fun r -> r.ComponentName = "AuditLog") |> _.Description
    Assert.Equal("Records what customers do", described "StorefrontApi")
    Assert.Equal("Records what the support team does", described "AdminPortal")
    Assert.Contains("AuditLog", componentsOf (monorepoApp "StorefrontApi"))
    Assert.Contains("AuditLog", componentsOf (monorepoApp "AdminPortal"))
    Assert.DoesNotContain("AuditLog", componentsOf (monorepoApp "OrderWorker"))

[<Fact>]
let ``Monorepo: components and their dependencies stay within their own app`` () =
    Assert.Equal<string list>([ "AuditLog"; "BasketController"; "CheckoutService" ], componentsOf (monorepoApp "StorefrontApi"))
    Assert.Equal<string list>([ "ShipmentBooker" ], componentsOf (monorepoApp "OrderWorker"))
    Assert.Equal<string list>([ "RefundsPage"; "AuditLog" ], componentsOf (monorepoApp "AdminPortal"))
    // the classes that carry only `[App]` (and a `[User]`) are no components of any app
    let entryPoints = [ "StorefrontApi"; "OrderWorker"; "AdminPortal" ]
    Assert.DoesNotContain(monorepoApps |> List.collect componentsOf, fun name -> List.contains name entryPoints)
    let basket = (monorepoApp "StorefrontApi").App.Components |> List.find (fun c -> c.Name = "BasketController")
    Assert.Equal<string list>([ "CheckoutService" ], basket.Dependencies |> List.map (_.Name))

[<Fact>]
let ``Monorepo: the apps reach each other inside the one system`` () =
    let graph = Graph.ofApps Detail.Apps (monorepoApps |> List.map (_.App))
    let edge (from: string) (``to``: string) = graph.Edges |> List.exists (fun e -> e.From = from && e.To = ``to``)
    let id (name: string) = graph.Nodes |> List.find (fun n -> n.Name = name && n.Kind = Graph.NodeKind.App) |> _.Id
    Assert.True(edge (id "StorefrontApi") (id "OrderWorker"), "StorefrontApi publishes to OrderWorker")
    Assert.True(edge (id "AdminPortal") (id "StorefrontApi"), "AdminPortal calls StorefrontApi")

[<Fact>]
let ``Monorepo: a class that names no app is left out with a warning that lists the apps`` () =
    // the same shape as the example, in memory: one project, three apps, one class that forgot `App =`
    let source = """
using Haya;
[App(Name = "StorefrontApi", System = "Shop")] public class StorefrontApi { }
[App(Name = "OrderWorker", System = "Shop")] public class OrderWorker { }
[App(Name = "AdminPortal", System = "Shop")] public class AdminPortal { }
[Responsibility(App = "OrderWorker", Description = "Books")] public class Booker { }
[Responsibility(Description = "Forgot")] public class Forgotten { }
[User("Customer", Description = "Buys")] public class Screen { }
"""
    let analysis = analyseProjects false [ "Shop", source ]
    let apps, diagnostics = Partition.apps analysis.Projects analysis.Components
    Assert.Equal<string list>([ "AdminPortal"; "OrderWorker"; "StorefrontApi" ], names apps)
    Assert.Equal<string list>([ "Booker" ], apps |> List.collect classes)
    Assert.All(diagnostics, fun d -> Assert.False d.IsError)
    Assert.Equal(2, diagnostics.Length)
    // the warning names the class and every app of the project to choose from
    Assert.Contains(diagnostics, fun d ->
        d.Message.Contains "Forgotten is left out"
        && [ "AdminPortal"; "OrderWorker"; "StorefrontApi" ] |> List.forall (fun app -> d.Message.Contains $"'{app}'"))
    Assert.Contains(diagnostics, fun d -> d.Message.Contains "Screen is left out")
