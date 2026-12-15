module UserTests

// ADR027: `User`, a collaborator preset for whoever or whatever uses an app (a person, an AI agent, a mobile app).

#nowarn "44"

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open InMemoryAnalysis
open Xunit

// ---- descriptors --------------------------------------------------------------------------------------------------

let private user name (description: string) kind relationship (cls: string) (source: string) : CollaboratorDescriptor =
    { Direction = Direction.Upstream; Interaction = Interaction.Unspecified; Tech = ""; Protocol = ""; DataDescription = $"{name} does"; Description = description
      Name = name; System = ""; Relationship = relationship; ComponentName = cls; ComponentSource = source
      Repository = ""; Owner = ""; Kind = kind; User = true; App = ""; Tags = []; Responsibilities = [] }

let private appOf name (collaborators: CollaboratorDescriptor list) : App =
    { Info = Some { Name = name; Description = $"{name} description"; System = "Shop"; Repository = ""; Owner = "Team"; Tech = ""
                    Kind = AppKind.Api; Lifecycle = ""; Tier = ""; Tags = [] }
      Language = Language.Unknown
      Components = []
      Responsibilities = []
      Importants = []
      Collaborators = collaborators ; Metrics = None; Shared = None; Systems = [] }

let private project name descriptors : ProjectContent = { Project = name; Descriptors = descriptors; AppClasses = []; Uses = [] }

let private appDecl name : Descriptor =
    AppDecl { Name = name; Description = ""; System = "Shop"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Api; Lifecycle = ""; Tier = ""; Tags = [] }

// ---- partition diagnostics ----------------------------------------------------------------------------------------

[<Fact>]
let ``A user descriptor, whatever it says, is not an error in the partition: what a User may say is checked by the analyser`` () =
    let withSystem = { user "Customer" "" AppKind.Person Relationship.External "Home" "Home.cs" with System = "Elsewhere" }
    let downstream = { user "Pager" "" AppKind.Person Relationship.Internal "Home" "Home.cs" with Direction = Direction.Downstream }
    let _, diagnostics = Partition.apps [ project "P" [ appDecl "Web"; Collaborator withSystem; Collaborator downstream ] ] []
    Assert.DoesNotContain(diagnostics, fun d -> d.IsError)

[<Fact>]
let ``UserDeclaration reports a missing name, a system and a downstream user`` () =
    let nameless = user "" "" AppKind.Person Relationship.External "Home" "Home.cs"
    let withSystem = { user "Customer" "" AppKind.Person Relationship.External "Home" "Home.cs" with System = "Elsewhere" }
    let downstream = { user "Pager" "" AppKind.Person Relationship.Internal "" "" with Direction = Direction.Downstream }
    Assert.Contains(UserDeclaration.problems nameless, fun d -> d.IsError && d.Message.Contains "has no name")
    Assert.Contains(UserDeclaration.problems withSystem, fun d -> d.IsError && d.Message.Contains "names a system")
    Assert.Contains(UserDeclaration.problems downstream, fun d -> d.IsError && d.Message.Contains "always upstream" && d.Message.Contains "an [App] class")
    Assert.Empty(UserDeclaration.problems (user "Customer" "" AppKind.Person Relationship.External "Home" "Home.cs"))

[<Fact>]
let ``Different descriptions of one user are a warning, the same one twice is not`` () =
    let a = user "Customer" "Pays" AppKind.Person Relationship.External "A" "A.cs"
    let b = { a with Description = "Browses"; ComponentName = "B"; ComponentSource = "B.cs" }
    let same = { a with ComponentName = "C"; ComponentSource = "C.cs" }
    let _, conflicting = Partition.apps [ project "P" [ appDecl "Web"; Collaborator a; Collaborator b ] ] []
    Assert.Contains(conflicting, fun d -> not d.IsError && d.Message.Contains "described differently" && d.Message.Contains "A.cs")
    let _, agreeing = Partition.apps [ project "P" [ appDecl "Web"; Collaborator a; Collaborator same ] ] []
    Assert.Empty agreeing

[<Fact>]
let ``A user placed with an explicit App goes to that app`` () =
    let u = { user "Customer" "" AppKind.Person Relationship.External "Home" "Home.cs" with App = "Worker" }
    let apps, diagnostics = Partition.apps [ project "P" [ appDecl "Web"; appDecl "Worker"; Collaborator u ] ] []
    Assert.Empty diagnostics
    Assert.Equal<string list>([], apps[0].App.Collaborators |> List.map (_.Name))
    Assert.Equal<string list>([ "Customer" ], apps[1].App.Collaborators |> List.map (_.Name))

// ---- graph --------------------------------------------------------------------------------------------------------

let private mixed =
    [ appOf "Web"
        [ user "customer" "" AppKind.Person Relationship.External "Home" "Web/Home.cs"
          user "Shopper App" "iOS and Android" AppKind.MobileApp Relationship.External "Home" "Web/Home.cs" ]
      appOf "Api"
        // the app class: no class of its own, so the user attaches to the app as a whole; its source sorts first
        [ { user "Customer" "Pays for the cart" AppKind.Person Relationship.External "" "" with DataDescription = "Uses the API" }
          user "Support Agent" "LLM agent" AppKind.Agent Relationship.Internal "Console" "Api/Console.cs" ] ]

let private graph = Graph.ofApps Detail.Components mixed

[<Fact>]
let ``Users of one name, whatever the case, are one node with the first description in source order`` () =
    let users = graph.Nodes |> List.filter (fun n -> n.Kind = Graph.NodeKind.User)
    Assert.Equal<string list>([ "user_customer"; "user_shopper_app"; "user_support_agent" ], users |> List.map (_.Id))
    let customer = users |> List.find (fun n -> n.Id = "user_customer")
    // the declaration on the app class has no source, so it sorts first: it gives the description, and the spelling of the name
    Assert.Equal("Customer", customer.Name)
    Assert.Equal("Pays for the cart", customer.Description)
    Assert.Equal(AppKind.Person, customer.AppKind)
    Assert.Equal(None, customer.Parent)

[<Fact>]
let ``A user node carries the kind of user`` () =
    let kindOf id = (graph.Nodes |> List.find (fun n -> n.Id = id)).AppKind
    Assert.Equal(AppKind.MobileApp, kindOf "user_shopper_app")
    Assert.Equal(AppKind.Agent, kindOf "user_support_agent")

[<Fact>]
let ``A user on the app class attaches to the app, a user on another class to that class`` () =
    let toApi = graph.Edges |> List.filter (fun e -> e.From = "user_customer" && e.To = "shop_api")
    Assert.Equal(1, toApi.Length)
    Assert.Empty toApi[0].ToComponents // the app as a whole
    let agent = graph.Edges |> List.find (fun e -> e.From = "user_support_agent")
    Assert.Equal<string list>([ "shop_api__console" ], agent.ToComponents)
    Assert.Equal<string list>([ "Console" ], graph.Nodes |> List.collect (_.Components) |> List.map (_.Name) |> List.filter (fun n -> n = "Console"))
    // the app class made no component
    Assert.DoesNotContain(graph.Nodes |> List.collect (_.Components), fun c -> c.Name = "")

[<Fact>]
let ``The graph json says user, with the kind of user`` () =
    let json = graph |> Encode.graph |> Serializer.toScriptSafeJson
    use doc = System.Text.Json.JsonDocument.Parse json
    let node id = doc.RootElement.GetProperty("nodes").EnumerateArray() |> Seq.find (fun n -> n.GetProperty("id").GetString() = id)
    Assert.Equal("user", (node "user_support_agent").GetProperty("kind").GetString())
    Assert.Equal("Agent", (node "user_support_agent").GetProperty("appKind").GetString())
    Assert.Equal("MobileApp", (node "user_shopper_app").GetProperty("appKind").GetString())
    Assert.Equal("0.11", doc.RootElement.GetProperty("version").GetString())

// ---- diagrams -----------------------------------------------------------------------------------------------------

[<Fact>]
let ``C4 draws a person as a person and an agent or a mobile app as a system with its kind in the description`` () =
    let text = Diagram.sprintMermaidC4L2 mixed
    Assert.Contains("Person_Ext(user_customer, \"Customer\", \"Pays for the cart\")", text)
    Assert.Contains("System_Ext(user_shopper_app, \"Shopper App\", \"[Mobile app] iOS and Android\")", text)
    Assert.Contains("System(user_support_agent, \"Support Agent\", \"[AI agent] LLM agent\")", text)
    // the arrows are labelled like any collaborator's
    Assert.Contains("Rel(user_support_agent, shop_api, \"Support Agent does\")", text)

[<Fact>]
let ``The context diagram draws the kinds inside or outside the enterprise boundary by relationship`` () =
    let text = Diagram.sprintMermaidC4L1 mixed
    Assert.Contains("  System(user_support_agent, \"Support Agent\", \"[AI agent] LLM agent\")", text) // internal: indented, in the boundary
    Assert.Contains("System_Ext(user_shopper_app, \"Shopper App\", \"[Mobile app] iOS and Android\")", text)
    Assert.Contains("Person_Ext(user_customer, \"Customer\", \"Pays for the cart\")", text)

[<Fact>]
let ``The component diagram draws the arrow from the class the user is on`` () =
    let text = Diagram.sprintMermaidC4L3 Detail.Components mixed
    Assert.Contains("System(user_support_agent, \"Support Agent\", \"[AI agent] LLM agent\")", text)
    Assert.Contains("Rel(user_support_agent, shop_api__console, ", text)

// ---- catalogs and crc ---------------------------------------------------------------------------------------------

[<Fact>]
let ``Backstage and Datadog leave every kind of user out`` () =
    let cmd format : Haya.Core.BackstageCommand = { InputPaths = []; OutputPath = ""; Format = format; CurrentDirectory = "" }
    let backstage = Backstage.generateCatalog (cmd DataFormat.Yaml) mixed
    for name in [ "Customer"; "customer"; "Shopper"; "shopper"; "Support Agent"; "support-agent" ] do
        Assert.DoesNotContain(name, backstage)
    let datadog = Datadog.generateCatalog { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" } mixed
    for name in [ "Customer"; "customer"; "Shopper"; "shopper"; "Support Agent"; "support-agent" ] do
        Assert.DoesNotContain(name, datadog)

[<Fact>]
let ``Crc lists users, an agent or a mobile app with its kind first, and no link for the app class`` () =
    let crc : Haya.Core.CrcCommand = { InputPaths = []; OutputPath = ""; IncludeL1Diagram = false; IncludeL2Diagram = false; CurrentDirectory = "" }
    let text = Crc.sprintMarkdown crc mixed
    Assert.Contains("|Support Agent|[Console](Api/Console.cs)|[AI agent] LLM agent|", text)
    Assert.Contains("|Shopper App|[Home](Web/Home.cs)|[Mobile app] iOS and Android|", text)
    Assert.Contains("|Customer||Pays for the cart|", text)

// ---- describe -----------------------------------------------------------------------------------------------------

[<Fact>]
let ``The user flag and the kind round-trip through describe, and the flag is left out for a collaborator`` () =
    let plain = { user "Db" "" AppKind.Database Relationship.Internal "C" "C.cs" with User = false; Direction = Direction.Downstream; System = "Shop" }
    let apps = [ appOf "Web" [ user "Support Agent" "LLM agent" AppKind.Agent Relationship.Internal "Console" "Console.cs"; plain ] ]
    let cmd format : Haya.Core.DescribeCommand = { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Apps; CurrentDirectory = "" }
    for format in [ DataFormat.Json; DataFormat.Yaml ] do
        let text = Describe.serialize (cmd format) apps
        match Decode.apps (if format = DataFormat.Json then "x.json" else "x.yaml") text with
        | Ok decoded -> Assert.True((apps = decoded))
        | Error e -> failwith e
    let json = Describe.serialize (cmd DataFormat.Json) apps
    Assert.Equal(1, json.Split("\"user\": true").Length - 1)
    Assert.Contains("\"kind\": \"Agent\"", json)

[<Fact>]
let ``A describe file from before the user flag reads a collaborator of kind Person as a user`` () =
    let text = """{"apps":[{"collaborators":[{"direction":"Upstream","name":"Customer","kind":"Person","relationship":"External"},{"direction":"Downstream","name":"Db","kind":"Database"}],"app":{"name":"A","description":"","system":"S","repository":"","owner":""},"responsibilities":[]}],"version":"0.8"}"""
    match Decode.apps "x.json" text with
    | Ok [ a ] ->
        Assert.True((a.Collaborators |> List.find (fun c -> c.Name = "Customer")).User)
        Assert.False((a.Collaborators |> List.find (fun c -> c.Name = "Db")).User)
    | other -> failwithf "unexpected %A" other

// ---- Roslyn -------------------------------------------------------------------------------------------------------

let private analyse (source: string) = (analyseWith Roslyn.ReferenceOptions.none [] source).Descriptors |> Descriptor.collaborators

let private userSource = """
using Haya;
[App(Name = "Web", System = "Shop")]
[User("Customer", Relationship = Relationship.External, Description = "Pays", DataDescription = "Uses the web")]
public class WebApp { }
[User("Shopper App", Kind = AppKind.MobileApp, DataDescription = "Checks out")]
[User(Name = "Support Agent", Kind = AppKind.Agent, Protocol = "MCP")]
public class Screen { }
[Collaborator(Name = "Db", System = "Shop")]
public class Repo { }
"""

[<Fact>]
let ``A User is a user collaborator: upstream, a person unless told otherwise, named by the argument or Name`` () =
    let cs = analyse userSource
    let get name = cs |> List.find (fun c -> c.Name = name)
    Assert.True((get "Customer").User)
    Assert.Equal(Direction.Upstream, (get "Customer").Direction)
    Assert.Equal(AppKind.Person, (get "Customer").Kind)
    Assert.Equal(Relationship.External, (get "Customer").Relationship)
    Assert.Equal(AppKind.MobileApp, (get "Shopper App").Kind)
    Assert.Equal(AppKind.Agent, (get "Support Agent").Kind)
    Assert.Equal("MCP", (get "Support Agent").Protocol)
    Assert.False((get "Db").User)
    Assert.Equal(Direction.Downstream, (get "Db").Direction)

[<Fact>]
let ``A user on the class that carries App names no class, one on another class names it`` () =
    let cs = analyse userSource
    let get name = cs |> List.find (fun c -> c.Name = name)
    Assert.Equal("", (get "Customer").ComponentName)
    Assert.Equal("", (get "Customer").ComponentSource)
    Assert.Equal("Screen", (get "Shopper App").ComponentName)
    Assert.Contains("Source.cs", (get "Shopper App").ComponentSource)

[<Fact>]
let ``A custom attribute derived from User takes its defaults from UserDefaults`` () =
    let source = """
using Haya;
[UserDefaults(Name = "Support Agent", Kind = AppKind.Agent, Relationship = Relationship.Internal, Protocol = "MCP")]
public class SupportAgentAttribute : UserAttribute { }
[SupportAgent(DataDescription = "refunds")]
public class Console { }
"""
    let c = analyse source |> List.exactlyOne
    Assert.True(c.User)
    Assert.Equal("Support Agent", c.Name)
    Assert.Equal(AppKind.Agent, c.Kind)
    Assert.Equal(Direction.Upstream, c.Direction)
    Assert.Equal("MCP", c.Protocol)
    Assert.Equal("refunds", c.DataDescription)

[<Fact>]
let ``A User with a System or a Direction, or no name, is an error in the analysed solution`` () =
    let source = """
using Haya;
[App(Name = "Web", System = "Shop")]
public class WebApp { }
[User("Pager", System = "Ops")]
public class B { }
[User("Notified", Direction = Direction.Downstream)]
public class C { }
[User(Description = "Nobody")]
public class D { }
"""
    let analysis = analyseProjects false [ "P", source ]
    let errors = analysis.Diagnostics |> List.filter (fun d -> d.IsError) |> List.map (_.Message)
    Assert.Equal(3, errors.Length)
    Assert.Contains(errors, fun m -> m.Contains "names a system")
    Assert.Contains(errors, fun m -> m.Contains "always upstream")
    Assert.Contains(errors, fun m -> m.Contains "has no name")

[<Fact>]
let ``A plain Collaborator of kind Person is a user that says what a collaborator may, and Agent or MobileApp stay applications`` () =
    let source = """
using Haya;
[App(Name = "Web", System = "Shop")]
public class WebApp { }
[Collaborator(Name = "Customer", Kind = AppKind.Person, Relationship = Relationship.External, Direction = Direction.Upstream, DataDescription = "Pays")]
public class A { }
[Collaborator(Name = "Pager", Kind = AppKind.Person, Direction = Direction.Downstream, System = "Ops", DataDescription = "Is paged")]
public class B { }
[Collaborator(Name = "Shopper App", Kind = AppKind.MobileApp, System = "Mobile")]
[Collaborator(Name = "Support Agent", Kind = AppKind.Agent, System = "AI")]
public class C { }
"""
    let analysis = analyseProjects false [ "P", source ]
    // nothing a plain collaborator says is an error, even a system or a downstream person
    Assert.Empty(analysis.Diagnostics)
    let _, diagnostics = Partition.apps analysis.Projects analysis.Components
    Assert.DoesNotContain(diagnostics, fun d -> d.IsError)
    let cs = analysis.Descriptors |> Descriptor.collaborators
    let get name = cs |> List.find (fun c -> c.Name = name)
    Assert.True((get "Customer").User)
    Assert.True((get "Pager").User)
    Assert.Equal(Direction.Downstream, (get "Pager").Direction)
    Assert.Equal("Ops", (get "Pager").System)
    Assert.False((get "Shopper App").User)
    Assert.Equal(AppKind.MobileApp, (get "Shopper App").Kind)
    Assert.False((get "Support Agent").User)
    Assert.Equal(AppKind.Agent, (get "Support Agent").Kind)

[<Fact>]
let ``A downstream person is drawn and graphed as a user, as before`` () =
    let pager = { user "Pager" "On call" AppKind.Person Relationship.Internal "Notifier" "Notifier.cs" with Direction = Direction.Downstream; DataDescription = "Is paged" }
    let apps = [ appOf "Web" [ pager ] ]
    let g = Graph.ofApps Detail.Apps apps
    Assert.Contains(g.Edges, fun e -> e.From = "shop_web" && e.To = "user_pager")

[<Fact>]
let ``The example solution has a customer, a mobile app and an agent as users`` () =
    let users = DescriptorTests.solutionApps |> List.collect (_.Collaborators) |> List.filter (_.User)
    let kinds = users |> List.map (fun u -> u.Name, u.Kind) |> List.distinct |> List.sort
    Assert.Equal<(string * AppKind) list>([ "Customer", AppKind.Person; "Shopper App", AppKind.MobileApp; "Support Agent", AppKind.Agent ], kinds)
    // the customer is declared twice: on the app class (the description) and on the class where the interaction happens
    let customer = users |> List.filter (fun u -> u.Name = "Customer")
    Assert.Equal(2, customer.Length)
    Assert.Contains(customer, fun u -> u.ComponentName = "" && u.Description <> "")
    Assert.Contains(customer, fun u -> u.ComponentName = "CustomerPayment")

// ---- the explorer -------------------------------------------------------------------------------------------------

[<Fact>]
let ``The explorer page carries the user nodes and the viewer knows the three kinds of user`` () =
    let html = Explore.sprintHtml ViewerSettings.none Detail.Components mixed
    // the data: a `user` node with the kind of user
    Assert.Contains("\"kind\":\"user\"", html.Replace(" ", "").Replace("\n", ""))
    Assert.Contains("\"appKind\":\"MobileApp\"", html.Replace(" ", "").Replace("\n", ""))
    // the viewer: it reads `user` nodes (not the old `person`) and draws an agent and a mobile app of its own
    Assert.Contains("n.kind===\"user\"", html.Replace(" ", ""))
    Assert.DoesNotContain("n.kind===\"person\"", html.Replace(" ", ""))
    Assert.Contains("MobileApp", html)
    Assert.Contains("Agent", html)

[<Fact>]
let ``A misspelt enum member or property is an error that names the attribute and where it is written, not a crash`` () =
    let source = """
using Haya;
[App(Name = "Web", Kind = AppKind.Web)]
public class A { }
[Important(Reason = "because")]
public class B { }
[User("Customer", Kind = AppKind.Persn)]
public class C { }
[User(Description = "Nobody")]
public class D { }
"""
    let analysis = analyseProjects false [ "P", source ]
    let shown = analysis.Diagnostics |> List.filter (fun d -> d.IsError) |> List.map Diagnostic.show
    Assert.Contains(shown, fun m -> m.Contains "[App] property 'Kind' has a value that does not exist: AppKind.Web" && m.Contains "(3,")
    Assert.Contains(shown, fun m -> m.Contains "[Important] has no property 'Reason'" && m.Contains "(5,")
    Assert.Contains(shown, fun m -> m.Contains "[User] property 'Kind' has a value that does not exist: AppKind.Persn")
    Assert.Contains(shown, fun m -> m.Contains "A user on D has no name" && m.Contains "(9,")
