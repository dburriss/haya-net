module InteractionTests

// ADR030: `Interaction` (`Publishes`, `Consumes`) on a collaborator, and what `impact --through-events` makes of it.

#nowarn "44"

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open InMemoryAnalysis
open Xunit

let private events = """
using Haya;
[App(Name = "Pub", System = "Shop", Owner = "A team")]
public class PubApp { }
[Responsibility(Description = "Announces orders")]
[Collaborator(Name = "Order Events", System = "Shop", Interaction = Interaction.Publishes, DataDescription = "OrderPlaced")]
public class OrderAnnouncer { }
[Collaborator(Name = "Order Events", System = "Shop", Interaction = Interaction.Publishes, Direction = Direction.Downstream)]
public class SameWayAnnouncer { }
"""

let private consumer = """
using Haya;
[App(Name = "Sub", System = "Shop", Owner = "B team")]
public class SubApp { }
[Responsibility(Description = "Handles orders")]
[Collaborator(Name = "Order Events", System = "Shop", Interaction = Interaction.Consumes, DataDescription = "OrderPlaced")]
public class OrderHandler { }
"""

let private downstream = """
using Haya;
[App(Name = "Ui", System = "Shop", Owner = "C team")]
public class UiApp { }
[Collaborator(Name = "Sub", System = "Shop")]
public class SubClient { }
"""

let private appsOf (projects: (string * string) list) =
    let analysis = analyseProjects false projects
    let apps, diagnostics = Partition.apps analysis.Projects analysis.Components
    Assert.DoesNotContain(analysis.Diagnostics @ diagnostics, fun d -> d.IsError)
    apps |> List.map (_.App)

[<Fact>]
let ``Publishes implies downstream and Consumes upstream, and the descriptor carries the interaction`` () =
    let analysis = analyseProjects false [ "Pub", events; "Sub", consumer ]
    Assert.Empty(analysis.Diagnostics)
    let cs = analysis.Descriptors |> Descriptor.collaborators
    let by cls = cs |> List.find (fun c -> c.ComponentName = cls)
    Assert.Equal((Interaction.Publishes, Direction.Downstream), ((by "OrderAnnouncer").Interaction, (by "OrderAnnouncer").Direction))
    Assert.Equal((Interaction.Consumes, Direction.Upstream), ((by "OrderHandler").Interaction, (by "OrderHandler").Direction))
    // saying the direction it implies is fine
    Assert.Equal((Interaction.Publishes, Direction.Downstream), ((by "SameWayAnnouncer").Interaction, (by "SameWayAnnouncer").Direction))

[<Fact>]
let ``A direction that contradicts the interaction is an error with the file and line of the Direction`` () =
    let source = """
using Haya;
[App(Name = "Web", System = "Shop")]
public class WebApp { }
[Collaborator(Name = "Bus", Interaction = Interaction.Publishes, Direction = Direction.Upstream)]
public class A { }
[Collaborator(Name = "Bus", Interaction = Interaction.Consumes, Direction = Direction.Downstream)]
public class B { }
[Collaborator(Name = "Bus", Interaction = Interaction.Consumes, Direction = Direction.Upstream)]
public class C { }
"""
    let analysis = analyseProjects false [ "P", source ]
    let errors = analysis.Diagnostics |> List.filter (fun d -> d.IsError)
    Assert.Equal(2, errors.Length)
    let shown = errors |> List.map Diagnostic.show
    Assert.Contains(shown, fun m -> m.Contains "P.cs(5," && m.Contains "'Bus' on A publishes, which is always downstream, but its Direction is upstream")
    Assert.Contains(shown, fun m -> m.Contains "P.cs(7," && m.Contains "'Bus' on B consumes, which is always upstream, but its Direction is downstream")

[<Fact>]
let ``A User may not publish or consume, and says so`` () =
    let source = """
using Haya;
[App(Name = "Web", System = "Shop")]
public class WebApp { }
[User("Pager", Interaction = Interaction.Consumes)]
public class B { }
"""
    let analysis = analyseProjects false [ "P", source ]
    let shown = analysis.Diagnostics |> List.filter (fun d -> d.IsError) |> List.map Diagnostic.show
    let m = shown |> List.exactlyOne
    Assert.Contains("P.cs(5,", m)
    Assert.Contains("The user 'Pager' on B consumes; a user only calls the app, remove Interaction", m)

[<Fact>]
let ``A custom collaborator attribute can bake the interaction in`` () =
    let source = """
using Haya;
[CollaboratorDefaults(Name = "Order Events", System = "Shop", Interaction = Interaction.Consumes)]
public class ConsumesOrdersAttribute : CollaboratorAttribute { }
[App(Name = "Sub", System = "Shop")]
public class SubApp { }
[ConsumesOrders(DataDescription = "OrderPlaced")]
public class Handler { }
"""
    let analysis = analyseProjects false [ "P", source ]
    Assert.Empty(analysis.Diagnostics)
    let c = analysis.Descriptors |> Descriptor.collaborators |> List.exactlyOne
    Assert.Equal((Interaction.Consumes, Direction.Upstream), (c.Interaction, c.Direction))

[<Fact>]
let ``A collaborator-only broker links a publisher and a consumer found in C# source`` () =
    let apps = appsOf [ "Pub", events; "Sub", consumer; "Ui", downstream ]
    let index = Index.ofGraph (Graph.ofApps Detail.Members apps) []
    // the broker has no [App]: it is a node only because collaborators name it
    let broker = (Index.tryFind index "app:shop_order_events").Value
    Assert.Equal("", broker.AppKind)
    let impact = (Index.impactWith { ThroughEvents = true } index "app:shop_pub").Value
    Assert.Equal<(string * int) list>([ "Sub", 1; "Ui", 2 ], impact.Affected |> List.map (fun a -> a.Entity.Name, a.Hop))
    Assert.Equal("Order Events", (impact.Affected |> List.find (fun a -> a.Entity.Name = "Sub")).Queue.Value.Name)
    Assert.Equal(0, impact.UnmarkedQueueLinks)
    // without events: nobody depends on the publisher
    Assert.Empty((Index.impact index "app:shop_pub").Value.Affected)

[<Fact>]
let ``A consumer's edge runs from the consumer to the broker, like a publisher's`` () =
    let apps = appsOf [ "Pub", events; "Sub", consumer ]
    let g = Graph.ofApps Detail.Apps apps
    let edge (from: string) = g.Edges |> List.find (fun e -> e.From = from)
    Assert.Equal((Interaction.Consumes, Direction.Upstream, "shop_order_events"), ((edge "shop_sub").Interaction, (edge "shop_sub").Direction, (edge "shop_sub").To))
    Assert.Equal((Interaction.Publishes, Direction.Downstream, "shop_order_events"), ((edge "shop_pub").Interaction, (edge "shop_pub").Direction, (edge "shop_pub").To))

let private sample : App =
    let c interaction : CollaboratorDescriptor =
        { Direction = Interaction.direction interaction None Direction.Downstream; Interaction = interaction; Tech = ""; Protocol = "AMQP"
          DataDescription = "OrderPlaced"; Description = ""; Name = "Bus"; System = "Shop"; Relationship = Relationship.Internal
          ComponentName = "C"; ComponentSource = "C.cs"; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = [] }
    App.ofDescriptors [ Collaborator (c Interaction.Publishes); Collaborator (c Interaction.Consumes); Collaborator (c Interaction.Unspecified) ]

[<Theory>]
[<InlineData("d.json")>]
[<InlineData("d.yaml")>]
let ``Describe writes the interaction only when there is one, and reads it back`` (file: string) =
    let format = if file.EndsWith ".yaml" then DataFormat.Yaml else DataFormat.Json
    let text = Describe.serialize { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Apps; CurrentDirectory = "" } [ sample ]
    Assert.Contains("0.16", text)
    Assert.Equal(2, text.Split("nteraction").Length - 1)
    Assert.Contains("Publishes", text)
    Assert.Contains("Consumes", text)
    Assert.DoesNotContain("Unspecified", text)
    match Decode.apps file text with
    | Ok [ decoded ] -> Assert.Equal(sample, decoded)
    | other -> failwith $"%A{other}"

[<Fact>]
let ``A describe document from before 0.11 decodes with no interaction`` () =
    let doc = """{"apps":[{"collaborators":[{"direction":"Upstream","name":"Bus","system":"Shop","componentName":"C","componentSource":"C.cs"}],"responsibilities":[]}],"version":"0.10"}"""
    match Decode.apps "x.json" doc with
    | Ok [ a ] -> Assert.Equal(Interaction.Unspecified, (a.Collaborators |> List.exactlyOne).Interaction)
    | other -> failwith $"%A{other}"

[<Fact>]
let ``The index version moved with the interaction, so an older cache is rebuilt`` () =
    Assert.Equal("0.9", Index.Version)
    let json = Index.encode (Index.persist "t" [] "lexical" [ sample ] [])
    let old = json.Replace("\"version\": \"0.9\"", "\"version\": \"0.3\"")
    match Index.decode old with
    | Error e -> Assert.Contains("another version", e)
    | Ok _ -> failwith "an older index should not be read"

[<Fact>]
let ``The link JSON and text say what an event link is`` () =
    let apps = appsOf [ "Pub", events; "Sub", consumer ]
    let index = Index.ofGraph (Graph.ofApps Detail.Members apps) []
    let out = (Index.links index "app:shop_sub").Out |> List.find (fun (l, e) -> l.Kind = Index.Collaborates && e.Kind = Index.App)
    Assert.Equal("consumes", (fst out).Interaction)
    Assert.Contains("\"interaction\": \"consumes\"", Serializer.toJson (Index.linkJson (fst out)))
