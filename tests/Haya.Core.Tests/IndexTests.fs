module IndexTests

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open Xunit

// The agent index (Index.fs): entities and links over the resolved graph and the type graph, queries, rendering, persistence.

// ---------------------------------------------------------------- a hand-made app

let private meta : MetaDescriptor =
    { AppName = "Orders"; Description = "Takes orders"; System = "Shop"; Repository = "org/orders"; Owner = "Orders Team"
      Tech = ".NET"; Kind = AppKind.Api; Lifecycle = "production"; Tier = "1" }

let private collaborator name system direction (component': string) : CollaboratorDescriptor =
    { Direction = direction; Tech = ""; Protocol = "HTTPS"; DataDescription = "Ship order"; Description = "Ships"
      AppName = name; System = system; Relationship = Relationship.Internal; ComponentName = component'
      ComponentSource = "Orders.cs"; Repository = ""; Owner = ""; Kind = AppKind.Unspecified }

let private person : CollaboratorDescriptor =
    { collaborator "Customer" "" Direction.Upstream "OrderController" with Kind = AppKind.Person; Protocol = ""; DataDescription = "Places orders" }

let private dep name via : ComponentDependency = { Name = name; Source = "Orders.cs"; Via = via }

let private detail name deps : ComponentDetail =
    { Name = name; Source = "Orders.cs"; Constructors = [ [ { Name = "repo"; Type = "OrderRepository" } ] ]
      Members = [ { Name = "PlaceOrder"; Kind = MemberKind.Method; Type = "Task"; Parameters = [ { Name = "id"; Type = "string" } ] } ]
      Dependencies = deps }

let private resp name text : Descriptor =
    Responsibility { Description = text; ComponentName = name; ComponentSource = "Orders.cs" }

let private app =
    App.ofDescriptors
        [ Meta meta
          resp "OrderController" "Accepts orders"
          resp "OrderService" "Prices and stores orders"
          resp "AuditTrail" "Only known from a describe file"
          Collaborator (collaborator "Shipping" "Logistics" Direction.Downstream "OrderService")
          Collaborator person ]
    |> App.withComponents
        [ detail "OrderController" [ dep "OrderService" [ "OrderFacade" ] ]
          detail "OrderService" []
          detail "AuditTrail" [] ]

let private tnode (key: string) name line : TypeNode =
    { Key = key; Name = name; Source = "Orders.cs"; Abstract = false; Line = line }

let private controller = tnode "Orders::global::Shop.Orders.OrderController" "OrderController" 10
let private facade = tnode "Orders::global::Shop.Orders.OrderFacade" "OrderFacade" 20
let private service = tnode "Orders::global::Shop.Orders.OrderService" "OrderService" 30
let private iface = { tnode "Orders::global::Shop.Orders.IOrderFacade" "IOrderFacade" 5 with Abstract = true }
let private repo = tnode "Orders::global::Shop.Data.OrderRepository" "OrderRepository" 40

let private edge a (b: TypeNode) inherits : TypeEdge = { From = (a: TypeNode).Key; To = b.Key; Inherits = inherits }

let private typeGraph : Index.TypeGraph =
    { App = "Orders"
      Nodes = [ controller; facade; service; iface; repo ]
      Edges =
        [ edge controller facade false
          edge facade service false
          edge facade iface true
          edge service repo false
          edge service service false                                   // a self edge is dropped
          { From = service.Key; To = "Orders::global::Not.There"; Inherits = false } ] } // an unknown node is dropped

let private build () =
    Index.ofGraph (Graph.ofApps Detail.Members [ app ]) [ typeGraph ]

let private ids (xs: Index.Entity list) = xs |> List.map (_.Id)

// ---------------------------------------------------------------- ids and entities

[<Fact>]
let ``Systems, apps and persons use the node ids, types the qualified name`` () =
    let ix = build ()
    Assert.True((Index.tryFind ix "sys:shop").IsSome)
    Assert.True((Index.tryFind ix "app:shop_orders").IsSome)
    Assert.True((Index.tryFind ix "sys:logistics").IsSome)
    Assert.True((Index.tryFind ix "person:person_customer").IsSome)
    // the assembly and global:: are stripped from the key
    Assert.True((Index.tryFind ix "t:Shop.Orders.OrderController").IsSome)
    Assert.True((Index.tryFind ix "t:Shop.Data.OrderRepository").IsSome)
    Assert.Equal("Shop.Orders.OrderController", (Index.tryFind ix "t:Shop.Orders.OrderController").Value.FullName)

[<Fact>]
let ``An annotated class is one entity with its responsibilities, members and line`` () =
    let ix = build ()
    let e = (Index.tryFind ix "t:Shop.Orders.OrderService").Value
    Assert.True(e.Annotated)
    Assert.Equal(30, e.Line)
    Assert.Equal("Orders.cs", e.Source)
    Assert.Equal("Prices and stores orders", e.Summary)
    Assert.Equal<string list>([ "Prices and stores orders" ], e.Responsibilities)
    Assert.Equal("PlaceOrder", e.Members.Head.Name)
    Assert.Equal(1, e.Constructors.Length)
    Assert.Equal("Orders Team", e.Owner)
    Assert.Equal("Shop", e.System)
    Assert.Equal("Orders", e.App)
    Assert.Equal(1, ix.Entities |> List.filter (fun x -> x.Name = "OrderService" && x.Kind = Index.Type) |> List.length)

[<Fact>]
let ``An unannotated type is an entity too`` () =
    let e = (Index.tryFind (build ()) "t:Shop.Orders.OrderFacade").Value
    Assert.False(e.Annotated)
    Assert.Equal("", e.Summary)
    Assert.Equal(20, e.Line)

[<Fact>]
let ``A component with no type node becomes an entity without a line, by its plain name`` () =
    let e = (Index.tryFind (build ()) "t:AuditTrail").Value
    Assert.True(e.Annotated)
    Assert.Equal(0, e.Line)
    Assert.Equal("Only known from a describe file", e.Summary)

[<Fact>]
let ``Without any type graph every component is still an entity`` () =
    let ix = Index.ofGraph (Graph.ofApps Detail.Members [ app ]) []
    Assert.Equal<string list>([ "t:AuditTrail"; "t:OrderController"; "t:OrderService" ], ix.Entities |> List.filter (fun e -> e.Kind = Index.Type) |> ids)

[<Fact>]
let ``TypeScript keys use the type name`` () =
    let ts = { typeGraph with Nodes = [ { Key = "src/orders.ts:123"; Name = "OrderService"; Source = "Orders.cs"; Abstract = false; Line = 3 } ]; Edges = [] }
    let ix = Index.ofGraph (Graph.ofApps Detail.Members [ app ]) [ ts ]
    Assert.Equal(3, (Index.tryFind ix "t:OrderService").Value.Line)

[<Fact>]
let ``A duplicate id gets ~2, ~3 in a fixed order`` () =
    let at source line key = { Key = key; Name = "Dup"; Source = source; Abstract = false; Line = line }
    let nodes = [ at "b.cs" 1 "A::global::N.Dup"; at "a.cs" 9 "B::global::N.Dup"; at "a.cs" 2 "C::global::N.Dup" ]
    let g : Index.TypeGraph = { App = "Orders"; Nodes = nodes; Edges = [] }
    let build order = Index.ofGraph (Graph.ofApps Detail.Members [ app ]) [ { g with Nodes = order } ]
    let a = build nodes
    let b = build (List.rev nodes)
    Assert.Equal<string list>([ "t:N.Dup"; "t:N.Dup~2"; "t:N.Dup~3" ], a.Entities |> List.filter (fun e -> e.Name = "Dup") |> ids)
    Assert.Equal(2, (Index.tryFind a "t:N.Dup").Value.Line)
    Assert.Equal(9, (Index.tryFind a "t:N.Dup~2").Value.Line)
    Assert.Equal(1, (Index.tryFind a "t:N.Dup~3").Value.Line)
    Assert.Equal(a, b)

// ---------------------------------------------------------------- links

let private has (ix: Index.Index) from target kind =
    ix.Links |> List.exists (fun l -> l.From = from && l.To = target && l.Kind = kind)

[<Fact>]
let ``Contains links system to app and app to types`` () =
    let ix = build ()
    Assert.True(has ix "sys:shop" "app:shop_orders" Index.Contains)
    Assert.True(has ix "app:shop_orders" "t:Shop.Orders.OrderService" Index.Contains)
    Assert.True(has ix "app:shop_orders" "t:AuditTrail" Index.Contains)

[<Fact>]
let ``References and Inherits come from the type graph, dropping self and unknown edges`` () =
    let ix = build ()
    Assert.True(has ix "t:Shop.Orders.OrderController" "t:Shop.Orders.OrderFacade" Index.References)
    Assert.True(has ix "t:Shop.Orders.OrderFacade" "t:Shop.Orders.IOrderFacade" Index.Inherits)
    Assert.False(has ix "t:Shop.Orders.OrderService" "t:Shop.Orders.OrderService" Index.References)
    let fromService = ix.Links |> List.filter (fun l -> l.From = "t:Shop.Orders.OrderService" && l.Kind = Index.References)
    Assert.Equal(1, fromService.Length)

[<Fact>]
let ``DependsOn carries the via`` () =
    let l = build () |> fun ix -> ix.Links |> List.find (fun l -> l.Kind = Index.DependsOn)
    Assert.Equal("t:Shop.Orders.OrderController", l.From)
    Assert.Equal("t:Shop.Orders.OrderService", l.To)
    Assert.Equal<string list>([ "OrderFacade" ], l.Via)

[<Fact>]
let ``Collaborates links nodes and the classes that call them`` () =
    let ix = build ()
    let app2shipping = ix.Links |> List.find (fun l -> l.From = "app:shop_orders" && l.To = "sys:logistics")
    Assert.Equal(Index.Collaborates, app2shipping.Kind)
    Assert.Equal("Ship order", app2shipping.Label)
    Assert.Equal("HTTPS", app2shipping.Protocol)
    Assert.Equal("downstream", app2shipping.Direction)
    Assert.True(has ix "t:Shop.Orders.OrderService" "sys:logistics" Index.Collaborates)
    // an upstream person: the edge runs person -> app, the class is linked to the person
    Assert.True(has ix "person:person_customer" "app:shop_orders" Index.Collaborates)
    Assert.True(has ix "t:Shop.Orders.OrderController" "person:person_customer" Index.Collaborates)

[<Fact>]
let ``Output is deterministic`` () =
    let a = build ()
    let b = Index.ofGraph (Graph.ofApps Detail.Members [ app ]) [ { typeGraph with Nodes = List.rev typeGraph.Nodes; Edges = List.rev typeGraph.Edges } ]
    Assert.Equal<Index.Link list>(a.Links, b.Links)
    Assert.Equal<string list>(ids a.Entities, ids b.Entities)

// ---------------------------------------------------------------- queries

let private branchIds (t: Index.Tree) = t.Branches |> List.map (fun b -> b.Entity.Id)

[<Fact>]
let ``neighbours follows the direction`` () =
    let ix = build ()
    let n dir = (Index.neighbours ix "t:Shop.Orders.OrderFacade" dir [] 1).Value |> branchIds
    Assert.Equal<string list>([ "t:Shop.Orders.IOrderFacade"; "t:Shop.Orders.OrderService" ], n Index.Out |> List.sort)
    Assert.Equal<string list>([ "app:shop_orders"; "t:Shop.Orders.OrderController" ], n Index.In |> List.sort)
    Assert.Equal(4, (n Index.Both).Length)

[<Fact>]
let ``neighbours filters link kinds`` () =
    let ix = build ()
    let t = (Index.neighbours ix "t:Shop.Orders.OrderFacade" Index.Both [ Index.Inherits ] 1).Value
    Assert.Equal<string list>([ "t:Shop.Orders.IOrderFacade" ], branchIds t)
    Assert.Equal(Index.Inherits, t.Branches.Head.Link.Kind)
    Assert.Equal(Index.Out, t.Branches.Head.Way)

[<Fact>]
let ``neighbours clamps depth to 1..2 and visits an entity once`` () =
    let ix = build ()
    let at d = (Index.neighbours ix "t:Shop.Orders.OrderController" Index.Out [ Index.References ] d).Value
    Assert.True((at 0).Branches.Head.Children.IsEmpty)
    let two = at 2
    Assert.Equal<string list>([ "t:Shop.Orders.OrderFacade" ], branchIds two)
    Assert.Equal<string list>([ "t:Shop.Orders.OrderService" ], two.Branches.Head.Children |> List.map (_.Entity.Id))
    // depth 5 is 2: the third hop (the repository) is not reached
    let five = at 5
    Assert.True(five.Branches.Head.Children.Head.Children.IsEmpty)
    // a cycle: both ways from the controller reach the facade only once, and the root never reappears
    let both = (Index.neighbours ix "t:Shop.Orders.OrderFacade" Index.Both [ Index.References; Index.DependsOn ] 2).Value
    let all = both.Branches |> List.collect (fun b -> b.Entity.Id :: (b.Children |> List.map (_.Entity.Id)))
    Assert.Equal(all.Length, (List.distinct all).Length)
    Assert.DoesNotContain("t:Shop.Orders.OrderFacade", all)

[<Fact>]
let ``neighbours of an unknown id is None`` () =
    Assert.True((Index.neighbours (build ()) "t:Nope" Index.Both [] 1).IsNone)

[<Fact>]
let ``filter by kind, system and owner ignores case`` () =
    let ix = build ()
    Assert.Equal<string list>([ "app:shop_orders" ], Index.filter ix (Some Index.App) None None None |> ids)
    Assert.Equal<string list>([ "person:person_customer" ], Index.filter ix (Some Index.Person) None None None |> ids)
    let shop = Index.filter ix None (Some "SHOP") None None
    Assert.Contains("app:shop_orders", ids shop)
    Assert.Contains("t:Shop.Orders.OrderService", ids shop)
    Assert.DoesNotContain("sys:logistics", ids shop)
    let owned = Index.filter ix (Some Index.Type) None (Some "orders team") None
    Assert.Equal(6, owned.Length)
    Assert.Empty(Index.filter ix None None (Some "nobody") None)
    Assert.Equal(ix.Entities.Length, (Index.filter ix None None None None).Length)

[<Fact>]
let ``filter by lifecycle ignores case`` () =
    let ix = build ()
    Assert.Equal<string list>([ "app:shop_orders" ], Index.filter ix None None None (Some "PRODUCTION") |> ids)
    Assert.Empty(Index.filter ix None None None (Some "deprecated"))

[<Fact>]
let ``exactFirst puts the named entities first, apps before types, others keep their order`` () =
    let ix = build ()
    let app = (Index.tryFind ix "app:shop_orders").Value
    let svc = (Index.tryFind ix "t:Shop.Orders.OrderService").Value
    let other = (Index.tryFind ix "t:AuditTrail").Value
    let other2 = (Index.tryFind ix "sys:logistics").Value
    let sorted = Index.exactFirst "Orders" [ other; svc; other2; app ] |> ids
    Assert.Equal<string list>([ app.Id; other.Id; svc.Id; other2.Id ], sorted)

[<Fact>]
let ``exactFirst matches the name, the id form and the full name ignoring spaces, underscores and dashes`` () =
    let ix = build ()
    let svc = (Index.tryFind ix "t:Shop.Orders.OrderService").Value
    let other = (Index.tryFind ix "t:AuditTrail").Value
    for q in [ "OrderService"; "order_service"; "order service"; "order-service"; "shop.orders.orderservice" ] do
        Assert.Equal<string list>([ svc.Id; other.Id ], Index.exactFirst q [ other; svc ] |> ids)
    Assert.Equal<string list>([ other.Id; svc.Id ], Index.exactFirst "order" [ other; svc ] |> ids)
    let app = (Index.tryFind ix "app:shop_orders").Value
    Assert.Equal<string list>([ app.Id; other.Id ], Index.exactFirst "shop_orders" [ other; app ] |> ids)
    Assert.Equal<string list>([ app.Id; other.Id ], Index.exactFirst "orders" [ other; app ] |> ids)

[<Fact>]
let ``document contains the lifecycle and tier`` () =
    let ix = build ()
    let lines = (Index.document ix (Index.tryFind ix "app:shop_orders").Value).Split '\n'
    Assert.Contains("production", lines)
    Assert.Contains("1", lines)

[<Fact>]
let ``document starts with the id and splits camelCase`` () =
    let ix = build ()
    let doc = Index.document ix (Index.tryFind ix "t:Shop.Orders.OrderService").Value
    let lines = doc.Split '\n'
    Assert.Equal("t:Shop.Orders.OrderService", lines[0])
    Assert.Contains("order service", lines)
    Assert.Contains("shop orders order service", lines)
    Assert.Contains("place order", lines)
    Assert.Contains("Prices and stores orders", lines)
    Assert.Contains("Orders Team", lines)
    // collaborators on its links: name and label
    Assert.Contains("Logistics", lines)
    Assert.Contains("Ship order", lines)

[<Fact>]
let ``Words split on case, dots and underscores`` () =
    let ix = build ()
    let e = { (Index.tryFind ix "t:AuditTrail").Value with Name = "PaymentGatewayClient"; FullName = "My_App.HTTPClient" }
    let lines = (Index.document ix e).Split '\n'
    Assert.Contains("payment gateway client", lines)
    Assert.Contains("my app http client", lines)

// ---------------------------------------------------------------- rendering

[<Fact>]
let ``renderFind shows a non-production lifecycle on an app line`` () =
    let ix = build ()
    let app = (Index.tryFind ix "app:shop_orders").Value
    Assert.DoesNotContain("[production]", Index.renderFind [ app ] 1 0)
    Assert.Contains("Orders [deprecated]", Index.renderFind [ { app with Lifecycle = "deprecated" } ] 1 0)
    Assert.DoesNotContain("[", Index.renderFind [ { app with Lifecycle = "Production" } ] 1 0)

[<Fact>]
let ``renderFind has one line per hit and a paging hint`` () =
    let ix = build ()
    let hits = Index.filter ix (Some Index.Type) None None None |> List.truncate 2
    let text = Index.renderFind hits 6 0
    let lines = text.Split '\n'
    Assert.Equal(3, lines.Length)
    Assert.StartsWith("t:AuditTrail  type  AuditTrail — Only known from a describe file", lines[0])
    Assert.Contains("--offset 2", lines[2])
    Assert.Contains("--kind", lines[2])
    Assert.Contains("--system", lines[2])
    Assert.DoesNotContain("more", Index.renderFind hits 2 0)
    Assert.Contains("Orders.cs:", Index.renderFind [ (Index.tryFind ix "t:Shop.Orders.OrderService").Value ] 1 0)

[<Fact>]
let ``renderNeighbours draws arrows, link kinds and via`` () =
    let ix = build ()
    let tree = (Index.neighbours ix "t:Shop.Orders.OrderController" Index.Both [] 1).Value
    let text = Index.renderNeighbours tree
    Assert.Contains("-> dependsOn via OrderFacade  t:Shop.Orders.OrderService", text)
    Assert.Contains("<- contains  app:shop_orders  app", text)
    Assert.Contains("-> collaborates \"Places orders\"  person:person_customer", text)

[<Fact>]
let ``renderNeighbours caps long output and says how to narrow`` () =
    let many = [ for i in 1 .. 80 -> tnode (sprintf "A::global::N.T%03d" i) (sprintf "T%03d" i) i ]
    let hub = tnode "A::global::N.Hub" "Hub" 1
    let g : Index.TypeGraph = { App = "Orders"; Nodes = hub :: many; Edges = many |> List.map (fun m -> edge hub m false) }
    let ix = Index.ofGraph (Graph.ofApps Detail.Members [ app ]) [ g ]
    let text = Index.renderNeighbours (Index.neighbours ix "t:N.Hub" Index.Out [] 1).Value
    let lines = text.Split '\n'
    Assert.Equal(Index.MaxNeighbourLines + 1, lines.Length)
    Assert.Contains("--edges", lines[lines.Length - 1])
    Assert.Contains("--depth 1", lines[lines.Length - 1])
    Assert.Contains("--direction", lines[lines.Length - 1])

[<Fact>]
let ``renderGet is concise by default and full on request`` () =
    let ix = build ()
    let e = (Index.tryFind ix "t:Shop.Orders.OrderService").Value
    let concise = Index.renderGet e (Index.links ix e.Id) false
    Assert.Contains("t:Shop.Orders.OrderService  type  OrderService", concise)
    Assert.Contains("at: Orders.cs:30", concise)
    Assert.Contains("owner: Orders Team", concise)
    Assert.Contains("links out: references 1, collaborates 1", concise)
    Assert.Contains("links in: contains 1, references 1, dependsOn 1", concise)
    Assert.DoesNotContain("members:", concise)
    let full = Index.renderGet e (Index.links ix e.Id) true
    Assert.Contains("members:", full)
    Assert.Contains("method PlaceOrder(string id): Task", full)
    Assert.Contains("constructors:", full)
    Assert.Contains("<- references  t:Shop.Orders.OrderFacade", full)

[<Fact>]
let ``JSON results are valid JSON`` () =
    let ix = build ()
    let e = (Index.tryFind ix "t:Shop.Orders.OrderService").Value
    let parse (s: string) = Flexi.Json.JsonValue.Parse s |> ignore
    parse (Index.findJson [ e ] 1 0)
    parse (Index.neighboursJson (Index.neighbours ix e.Id Index.Both [] 2).Value)
    parse (Index.getJson e (Index.links ix e.Id) true)

// ---------------------------------------------------------------- persistence

[<Fact>]
let ``Persisted index round-trips and rebuilds the same index`` () =
    let p = Index.persist "2026-01-01T00:00:00Z" [ "Orders.sln" ] "hybrid" [ app ] [ typeGraph ]
    match Index.decode (Index.encode p) with
    | Error e -> failwith e
    | Ok back ->
        Assert.Equal(Index.Version, back.Version)
        Assert.Equal("2026-01-01T00:00:00Z", back.CreatedAt)
        Assert.Equal<string list>([ "Orders.sln" ], back.Inputs)
        Assert.Equal("hybrid", back.Search)
        Assert.Equal<Index.TypeGraph list>([ typeGraph ], back.TypeGraphs)
        let apps = Index.apps back |> Result.defaultWith failwith
        let rebuilt = Index.ofGraph (Graph.ofApps Detail.Members apps) back.TypeGraphs
        let fresh = build ()
        Assert.Equal<Index.Link list>(fresh.Links, rebuilt.Links)
        Assert.Equal<Index.Entity list>(fresh.Entities, rebuilt.Entities)

[<Fact>]
let ``Decoding something else is an error`` () =
    Assert.True((Index.decode "{}" |> Result.isError))
    Assert.True((Index.decode "not json" |> Result.isError))

// ---------------------------------------------------------------- the example solution

let private example =
    lazy (
        task {
            let! sln = "../../../../../examples/dotnet/Example.sln" |> Roslyn.openSolutionWith [ "Configuration", DescriptorTests.configuration ]
            let! a = sln |> Descriptors.getAnalysisWithOptions { Members = true; TypeGraph = true } Roslyn.ReferenceOptions.none "" Descriptors.attributeNames
            let apps = [ App.ofDescriptors a.Descriptors |> App.withComponents a.Components ]
            let nodes, edges = a.TypeGraph.Value
            let ix = Index.ofGraph (Graph.ofApps Detail.Members apps) [ { App = "PaymentsApi"; Nodes = nodes; Edges = edges } ]
            return ix
        } |> Async.AwaitTask |> Async.RunSynchronously)

[<Fact>]
let ``The example's types have ids, annotations and lines`` () =
    let ix = example.Value
    let e = (Index.tryFind ix "t:Example.CreditCardPaymentUsecase").Value
    Assert.True(e.Annotated)
    Assert.True(e.Line > 0)
    Assert.Contains("HayaEcomm.cs", e.Source)
    Assert.Equal("Handles order processing", e.Summary)
    // an unannotated type
    let g = (Index.tryFind ix "t:Example.CardGateway").Value
    Assert.False(g.Annotated)
    Assert.True(g.Line > 0)
    // every type entity of the C# example has a line
    Assert.True(ix.Entities |> List.filter (fun x -> x.Kind = Index.Type) |> List.forall (fun x -> x.Line > 0))

[<Fact>]
let ``The example's links`` () =
    let ix = example.Value
    Assert.True(has ix "t:Example.PaymentsController" "t:Example.PaymentService" Index.References)
    Assert.True(has ix "t:Example.CardPaymentFlow" "t:Example.IPaymentFlow" Index.Inherits)
    let via = ix.Links |> List.find (fun l -> l.Kind = Index.DependsOn && l.From = "t:Example.PaymentsController" && l.To = "t:Example.VisaPaymentService")
    Assert.Equal<string list>([ "PaymentService"; "CardGateway" ], via.Via)
    Assert.True(ix.Links |> List.exists (fun l -> l.Kind = Index.Collaborates && l.From = "t:Example.VisaPaymentService"))
    Assert.True(ix.Links |> List.exists (fun l -> l.Kind = Index.Contains && l.To = "t:Example.CardGateway"))

// ---------------------------------------------------------------- impact (blast radius)

let private appOf name owner (collabs: (string * Direction) list) : App =
    let m = { meta with AppName = name; Owner = owner; System = "Shop" }
    App.ofDescriptors
        [ yield Meta m
          for (target, dir) in collabs ->
              Collaborator { collaborator target "" dir "Svc" with Relationship = Relationship.Internal } ]

// Web -> Api -> Db; Web2 -> Api and Web2 -> Db; Anon (no owner) -> Db; Db -> Reports is declared upstream on Reports'
// side (Db depends on nothing there); Reports declares Db as upstream, so Db calls Reports.
let private impactIndex () =
    let apps =
        [ appOf "Web" "Team W" [ "Api", Direction.Downstream ]
          appOf "Web2" "Team W" [ "Api", Direction.Downstream; "Db", Direction.Downstream ]
          appOf "Api" "Team A" [ "Db", Direction.Downstream ]
          appOf "Anon" "" [ "Db", Direction.Downstream ]
          appOf "Db" "Team D" []
          appOf "Reports" "Team R" [ "Db", Direction.Upstream ]
          { appOf "Reports2" "Team R" [] with Collaborators = [ person ] } ]
    let tg : Index.TypeGraph = { App = "Db"; Nodes = [ tnode "Db::global::Shop.Db.Store" "Store" 1 ]; Edges = [] }
    Index.ofGraph (Graph.ofApps Detail.Members apps) [ tg ]

let private affected (i: Index.Impact) = i.Affected |> List.map (fun a -> a.Entity.Name, a.Hop)

[<Fact>]
let ``Impact follows who depends on the app, hop by hop, each app once`` () =
    let ix = impactIndex ()
    let i = (Index.impact ix "app:shop_db").Value
    // Web2 depends on Db directly and through Api: it stays at hop 1
    Assert.Equal<(string * int) list>([ "Anon", 1; "Api", 1; "Web2", 1; "Web", 2 ], affected i)

[<Fact>]
let ``Impact respects the collaborator direction`` () =
    let ix = impactIndex ()
    // Reports names Db upstream: Db calls Reports, so Db going down does not affect Reports ...
    Assert.DoesNotContain("Reports", affected (Index.impact ix "app:shop_db").Value |> List.map fst)
    // ... but Reports going down affects Db and everything on top of it
    let r = (Index.impact ix "app:shop_reports").Value
    Assert.Equal<(string * int) list>([ "Db", 1; "Anon", 2; "Api", 2; "Web2", 2; "Web", 3 ], affected r)

[<Fact>]
let ``Impact groups the teams by owner, an empty owner under (unknown)`` () =
    let i = (Index.impact (impactIndex ()) "app:shop_db").Value
    Assert.Equal<(string * string list) list>(
        [ "(unknown)", [ "Anon" ]; "Team A", [ "Api" ]; "Team W", [ "Web"; "Web2" ] ], i.Teams)
    Assert.StartsWith("Db down → 4 apps, 3 teams", Index.renderImpact i)

[<Fact>]
let ``Impact ignores persons`` () =
    let ix = impactIndex ()
    let r = (Index.impact ix "app:shop_reports").Value
    Assert.DoesNotContain(r.Affected, fun a -> a.Entity.Kind = Index.Person)
    // a person that calls an app does not make it affected, and an app only a person calls affects nothing
    Assert.Empty((Index.impact ix "app:shop_reports2").Value.Affected)

[<Fact>]
let ``Impact resolves a type to its app`` () =
    let ix = impactIndex ()
    let id = (ix.Entities |> List.find (fun e -> e.Kind = Index.Type && e.Name = "Store")).Id
    let viaType = (Index.impact ix id).Value
    Assert.Equal("Db", viaType.Root.Name.Replace("Store", "Db"))
    Assert.Equal<(string * int) list>(affected (Index.impact ix "app:shop_db").Value, affected viaType)
    Assert.True((Index.impact ix "app:nope").IsNone)

[<Fact>]
let ``Impact says why each app is affected: what it needs, and the link`` () =
    let ix = impactIndex ()
    let i = (Index.impact ix "app:shop_db").Value
    let by name = i.Affected |> List.find (fun a -> a.Entity.Name = name)
    let api = by "Api"
    Assert.Equal("Db", api.Needs.Name)
    Assert.Equal("app:shop_api", api.Link.From)
    Assert.Equal("app:shop_db", api.Link.To)
    Assert.True(api.Queue.IsNone)
    // hop 2: Web needs the hop 1 app Api
    let web = by "Web"
    Assert.Equal(2, web.Hop)
    Assert.Equal("Api", web.Needs.Name)
    let text = Index.renderImpact i
    Assert.Contains("  app:shop_web  Web  Team W  needs Api", text)
    let json = Index.impactJson i
    Assert.Contains("\"needs\": \"app:shop_api\"", json.Replace("\":\"", "\": \""))
    Assert.DoesNotContain("\"queue\"", json)

// ---------------------------------------------------------------- impact through events

// Pub publishes to Bus (a queue); Sub1 and Sub2 consume from it; Ui calls Sub1; Caller calls Pub; Other publishes to a
// different queue Bus2 that nobody else uses.
let private eventsIndex () =
    let app name kind (collabs: (string * string) list) : App =
        let m = { meta with AppName = name; Owner = name + " team"; System = "Shop"; Kind = kind }
        App.ofDescriptors
            [ yield Meta m
              for (target, what) in collabs ->
                  Collaborator { collaborator target "" Direction.Downstream "Svc" with DataDescription = what; Relationship = Relationship.Internal } ]
    let apps =
        [ app "Bus" AppKind.Queue []
          app "Bus2" AppKind.Queue []
          app "Pub" AppKind.Api [ "Bus", "Publish OrderPlaced" ]
          app "Sub1" AppKind.Worker [ "Bus", "Consume orders" ]
          app "Sub2" AppKind.Worker [ "Bus", "Reads the stream" ]
          app "Ui" AppKind.Api [ "Sub1", "Calls" ]
          app "Caller" AppKind.Api [ "Pub", "Calls" ]
          app "Other" AppKind.Api [ "Bus2", "Emits changes" ] ]
    Index.ofGraph (Graph.ofApps Detail.Members apps) []

let private names (i: Index.Impact) = i.Affected |> List.map (fun a -> a.Entity.Name, a.Hop)

[<Fact>]
let ``Publish verbs are recognised, anything else is a consumer`` () =
    for t in [ "Publish OrderPlaced"; "publishes events"; "Produces orders"; "Emit changes"; "Announce price"; "Send events"; "Write to topic X" ] do
        Assert.True(Index.isPublish t, t)
    for t in [ "Consume orders"; "Product changes"; "Reads the stream"; "" ] do
        Assert.False(Index.isPublish t, t)

[<Fact>]
let ``Impact without events ignores who consumes what a producer publishes`` () =
    let ix = eventsIndex ()
    Assert.Equal<(string * int) list>([ "Caller", 1 ], names (Index.impact ix "app:shop_pub").Value)

[<Fact>]
let ``Impact through events adds the consumers of a queue the producer publishes to, and what depends on them`` () =
    let ix = eventsIndex ()
    let i = (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value
    Assert.Equal<(string * int) list>([ "Caller", 1; "Sub1", 1; "Sub2", 1; "Ui", 2 ], names i)
    // a consumer is not a producer: nothing flows back to the producer or to the other consumer
    let s = (Index.impactWith { ThroughEvents = true } ix "app:shop_sub1").Value
    Assert.Equal<(string * int) list>([ "Ui", 1 ], names s)

[<Fact>]
let ``Impact through events names the queue and the publisher a consumer is reached from`` () =
    let ix = eventsIndex ()
    let i = (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value
    let by name = i.Affected |> List.find (fun a -> a.Entity.Name = name)
    let sub1 = by "Sub1"
    Assert.Equal("Pub", sub1.Needs.Name)
    Assert.Equal("Bus", sub1.Queue.Value.Name)
    Assert.Equal("Consume orders", sub1.Link.Label)
    Assert.True((by "Caller").Queue.IsNone)
    Assert.Equal("Sub1", (by "Ui").Needs.Name)
    let text = Index.renderImpact i
    Assert.Contains("consumes Bus \"Consume orders\" from Pub", text)
    Assert.Contains("needs Pub \"Calls\"", text)
    let json = (Index.impactJson i).Replace("\":\"", "\": \"")
    Assert.Contains("\"queue\": \"app:shop_bus\"", json)
    Assert.Contains("\"label\": \"Consume orders\"", json)

[<Fact>]
let ``Impact through events follows a producer reached part way along the walk`` () =
    let ix = eventsIndex ()
    // Other publishes to Bus2, which has no consumer: nothing extra. Bus going down is the plain dependency reading.
    Assert.Empty((Index.impactWith { ThroughEvents = true } ix "app:shop_other").Value.Affected)
    let b = (Index.impactWith { ThroughEvents = true } ix "app:shop_bus").Value
    Assert.Equal<string list>([ "Pub"; "Sub1"; "Sub2"; "Caller"; "Ui" ] |> List.sort, names b |> List.map fst |> List.sort)

[<Fact>]
let ``An index written before the search mode existed loads as lexical`` () =
    let p = Index.persist "2026-01-01T00:00:00Z" [ "Orders.sln" ] "hybrid" [ app ] [ typeGraph ]
    let text = Index.encode p
    let old = System.Text.RegularExpressions.Regex.Replace(text, "\"search\":\\s*\"hybrid\",?", "")
    Assert.DoesNotContain("\"search\"", old)
    match Index.decode old with
    | Error e -> failwith e
    | Ok back -> Assert.Equal("lexical", back.Search)
