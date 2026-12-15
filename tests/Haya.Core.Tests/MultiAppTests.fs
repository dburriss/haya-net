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
    AppDecl { Name = name; Description = ""; System = "S"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }

let private resp (cls: string) (app: string) : Descriptor =
    Responsibility { Description = $"{cls} work"; ComponentName = cls; ComponentSource = $"{cls}.cs"; App = app; Tags = [] }

let private collab (cls: string) (app: string) : Descriptor =
    Collaborator
        { Direction = Direction.Downstream; Interaction = Interaction.Unspecified; Tech = ""; Protocol = ""; DataDescription = ""; Description = ""
          Name = "Other"; System = "S"; Relationship = Relationship.Internal; ComponentName = cls; ComponentSource = $"{cls}.cs"
          Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = app; Tags = []; Responsibilities = [] }

let private project name descriptors : ProjectContent = { Project = name; Descriptors = descriptors; AppClasses = []; Uses = [] }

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
      Dependencies = uses |> List.map (fun (n, s) -> { Name = n; Source = s; Via = [] }); Metrics = None }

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

// ---- A class that names no app is placed by what reaches it (ADR027) ---------------------------------------------

let private appClass app cls : AppClass = { AppName = app; ClassName = cls; ClassSource = $"{cls}.cs" }
let private use' (from: string) (``to``: string) : ClassUse = { FromName = from; FromSource = $"{from}.cs"; ToName = ``to``; ToSource = $"{``to``}.cs" }

/// One project, two apps: `Web` and `Jobs` are their entry points; the classes that name no app are placed by what reaches them.
let private shop (descriptors: Descriptor list) (uses: ClassUse list) =
    { Project = "Shop"; Descriptors = [ appDecl "Web"; appDecl "Jobs" ] @ descriptors
      AppClasses = [ appClass "Web" "Web"; appClass "Jobs" "Jobs" ]; Uses = uses }

[<Fact>]
let ``Partition: a class that names no app belongs to the app that reaches it, also through other classes`` () =
    let apps, diagnostics =
        Partition.apps
            [ shop [ resp "Orders" "Web"; resp "Pricing" ""; resp "Tax" ""; resp "Mailer" "Jobs" ]
                   [ use' "Orders" "Pricing"; use' "Pricing" "Tax" ] ]
            []
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Orders"; "Pricing"; "Tax" ], classes apps[1] |> List.sort)
    Assert.Equal<string list>([ "Mailer" ], classes apps[0])

[<Fact>]
let ``Partition: a class reached by two apps belongs to both`` () =
    let apps, diagnostics =
        Partition.apps
            [ shop [ resp "Orders" "Web"; resp "Mailer" "Jobs"; resp "Audit" "" ] [ use' "Orders" "Audit"; use' "Mailer" "Audit" ] ]
            []
    Assert.Empty diagnostics
    Assert.Contains("Audit", classes apps[0])
    Assert.Contains("Audit", classes apps[1])

[<Fact>]
let ``Partition: a class that nothing reaches is left out with a warning`` () =
    let apps, diagnostics =
        Partition.apps [ shop [ resp "Orders" "Web"; resp "Lost" ""; resp "Other" "" ] [ use' "Lost" "Other" ] ] []
    Assert.DoesNotContain(apps |> List.collect classes, fun c -> c = "Lost" || c = "Other")
    Assert.Equal(2, diagnostics.Length)
    Assert.Contains(diagnostics, fun d -> not d.IsError && d.Message.Contains "Lost is left out")

[<Fact>]
let ``Partition: a cycle between classes is walked once`` () =
    let apps, diagnostics =
        Partition.apps
            [ shop [ resp "Orders" "Web"; resp "A" ""; resp "B" "" ] [ use' "Orders" "A"; use' "A" "B"; use' "B" "A"; use' "B" "Orders" ] ]
            []
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "A"; "B"; "Orders" ], classes apps[1] |> List.sort)
    Assert.Empty (classes apps[0])

[<Fact>]
let ``Partition: the walk stops at a class of another app`` () =
    // Web reaches Mailer (placed in Jobs), which reaches Shared: Shared is Jobs's, not Web's
    let apps, _ =
        Partition.apps [ shop [ resp "Orders" "Web"; resp "Mailer" "Jobs"; resp "Shared" "" ] [ use' "Orders" "Mailer"; use' "Mailer" "Shared" ] ] []
    Assert.Equal<string list>([ "Orders" ], classes apps[1])
    Assert.Equal<string list>([ "Mailer"; "Shared" ], classes apps[0] |> List.sort)

[<Fact>]
let ``Partition: the dependencies of components count as well, and a class with no component is still placed`` () =
    let apps, diagnostics =
        Partition.apps
            [ { shop [ resp "Orders" "Web"; resp "Pricing" "" ] [] with Uses = [] } ]
            [ component' "Orders" "Orders.cs" [ "Pricing", "Pricing.cs" ]; component' "Pricing" "Pricing.cs" [] ]
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Orders"; "Pricing" ], apps[1].App.Components |> List.map (_.Name))

[<Fact>]
let ``Partition: a class with only App is a component of its app, and a root for the classes it reaches`` () =
    let apps, diagnostics =
        Partition.apps
            [ shop [ resp "Helper" "" ] [ use' "Jobs" "Helper" ] ]
            [ component' "Web" "Web.cs" []; component' "Jobs" "Jobs.cs" [ "Helper", "Helper.cs" ]; component' "Helper" "Helper.cs" [] ]
    Assert.Empty diagnostics
    Assert.Equal<string list>([ "Web" ], apps[1].App.Components |> List.map (_.Name))
    Assert.Equal<string list>([ "Helper"; "Jobs" ], apps[0].App.Components |> List.map (_.Name) |> List.sort)
    // the entry point has no responsibility of its own, and Helper is placed with the app that reaches it
    Assert.Equal<string list>([ "Helper" ], classes apps[0])

[<Fact>]
let ``Partition: a user on an App class stays on the app, and the class is a component`` () =
    let user : Descriptor =
        Collaborator
            { Direction = Direction.Upstream; Interaction = Interaction.Unspecified; Tech = ""; Protocol = ""; DataDescription = "Opens"; Description = "Someone"
              Name = "Customer"; System = ""; Relationship = Relationship.Internal; ComponentName = ""; ComponentSource = ""
              Repository = ""; Owner = ""; Kind = AppKind.Person; User = true; App = "Web"; Tags = []; Responsibilities = [] }
    let apps, diagnostics =
        Partition.apps [ shop [ user ] [] ] [ component' "Web" "Web.cs" [] ]
    Assert.Empty diagnostics
    let web = apps |> List.find (fun a -> (App.info a.App).Name = "Web")
    Assert.Equal<string list>([ "Customer" ], web.App.Collaborators |> List.map (_.Name))
    Assert.Equal<string list>([ "Web" ], web.App.Components |> List.map (_.Name))
    Assert.Equal(1, apps |> List.collect (fun a -> a.App.Collaborators) |> List.length)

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
let ``App on a class is found, and the class is a component of its app`` () =
    let analysis = analyseProjects true [ "Api", apiSource ]
    let app = analysis.Descriptors |> Descriptor.apps |> List.exactlyOne
    Assert.Equal("Api", app.Name)
    Assert.Equal(AppKind.Api, app.Kind)
    // `ApiApp` carries only `[App]`: it is a component of its app, a root for placing the classes that name no app
    Assert.Contains(analysis.Components, fun c -> c.Name = "ApiApp")
    let apps, _ = Partition.apps analysis.Projects analysis.Components
    Assert.Contains(apps[0].App.Components, fun c -> c.Name = "ApiApp")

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

// ---- Placed by reference, from real source (ADR027) ---------------------------------------------------------------

let private placedBySource = """
using Haya;
[App(Name = "Web", System = "Shop")] [User("Customer", Description = "Buys", DataDescription = "Browses")] public class WebApp { }
[App(Name = "Jobs", System = "Shop")] public class JobsApp { }
[Responsibility(App = "Web", Description = "Takes orders")] public class Orders(Pricing pricing) { }
public class Pricing(TaxTable table) { }
public class TaxTable(Ledger ledger) { }
[Responsibility(Description = "Keeps the books")] public class Ledger { }
[Responsibility(Description = "Nobody uses it")] public class Orphan { }
"""

[<Theory>]
[<InlineData(false)>]
[<InlineData(true)>]
let ``A class that names no app is placed by what reaches it, through classes without attributes, at any depth`` (members: bool) =
    let analysis = analyseProjects members [ "Shop", placedBySource ]
    let apps, diagnostics = Partition.apps analysis.Projects analysis.Components
    let web = apps |> List.find (fun a -> (App.info a.App).Name = "Web")
    let jobs = apps |> List.find (fun a -> (App.info a.App).Name = "Jobs")
    Assert.Equal<string list>([ "Ledger"; "Orders" ], web.App.Responsibilities |> List.map (_.ComponentName) |> List.sort)
    Assert.Empty jobs.App.Responsibilities
    // Orphan is reached by no app
    Assert.Contains(diagnostics, fun d -> not d.IsError && d.Message.Contains "Orphan is left out")
    Assert.Equal(1, diagnostics.Length)
    // the user on the [App] class goes with that class's own app although the project declares two
    Assert.Equal<string list>([ "Customer" ], web.App.Collaborators |> List.map (_.Name))
    // components follow the depth: none unless members were asked for
    if members then
        Assert.Equal<string list>([ "Ledger"; "Orders"; "WebApp" ], web.App.Components |> List.map (_.Name) |> List.sort)
        Assert.Equal<string list>([ "JobsApp" ], jobs.App.Components |> List.map (_.Name))
    else
        Assert.Empty analysis.Components

// ---- The example solution has two apps -----------------------------------------------------------------------------

[<Fact>]
let ``The example solution has two apps, the second in its own project`` () =
    let apps = DescriptorTests.solutionApps
    Assert.Equal<string list>([ "PaymentsApi"; "ReceiptWorker" ], apps |> List.map (fun a -> (App.info a).Name))
    let worker = apps[1]
    // `ReceiptRecorder` is in the Example project and names the worker with `App =`
    Assert.Equal<string list>([ "PaymentAuditListener"; "PaymentCompletedListener"; "ReceiptRecorder"; "ReceiptSender" ], worker.Responsibilities |> List.map (_.ComponentName) |> List.sort)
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
        return! sln |> Descriptors.getAnalysisWithOptions { Members = true; TypeGraph = false; Metrics = false } Roslyn.ReferenceOptions.none "" Descriptors.attributeNames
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
let ``Monorepo: each class is in the app its attribute names, or the app that reaches it`` () =
    // PricingRules names no app: CheckoutService uses PriceList (no attribute), which uses PricingRules
    Assert.Equal<string list>([ "AuditLog"; "BasketController"; "CheckoutService"; "PricingRules" ], responsibilitiesOf (monorepoApp "StorefrontApi"))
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
    Assert.Equal<string list>([ "AuditLog"; "BasketController"; "CheckoutService"; "DiscountCodes"; "PricingRules"; "StorefrontApi" ], componentsOf (monorepoApp "StorefrontApi") |> List.sort)
    Assert.Equal<string list>([ "OrderWorker"; "ShipmentBooker" ], componentsOf (monorepoApp "OrderWorker") |> List.sort)
    Assert.Equal<string list>([ "AdminPortal"; "AuditLog"; "RefundsPage" ], componentsOf (monorepoApp "AdminPortal") |> List.sort)
    // the classes that carry only `[App]` (and a `[User]`) are components of their own app, and of no other
    Assert.DoesNotContain(componentsOf (monorepoApp "OrderWorker"), fun name -> name = "StorefrontApi" || name = "AdminPortal")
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
