module IndexTests

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open Xunit

// The agent index (Index.fs): entities and links over the resolved graph and the type graph, queries, persistence.

// ---------------------------------------------------------------- a hand-made app

let private meta : AppDescriptor =
    { Name = "Orders"; Description = "Takes orders"; System = "Shop"; Repository = "org/orders"; Owner = "Orders Team"
      Tech = ".NET"; Kind = AppKind.Api; Lifecycle = "production"; Tier = "1"; Tags = [] }

let private collaborator name system direction (component': string) : CollaboratorDescriptor =
    { Direction = direction; Interaction = Interaction.Unspecified; Tech = ""; Protocol = "HTTPS"; DataDescription = "Ship order"; Description = "Ships"
      Name = name; System = system; Relationship = Relationship.Internal; ComponentName = component'
      ComponentSource = "Orders.cs"; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = [] }

let private person : CollaboratorDescriptor =
    { collaborator "Customer" "" Direction.Upstream "OrderController" with Kind = AppKind.Person; User = true; Protocol = ""; DataDescription = "Places orders" }

let private dep name via : ComponentDependency = { Name = name; Source = "Orders.cs"; Via = via }

let private detail name deps : ComponentDetail =
    { Name = name; Source = "Orders.cs"; Constructors = [ [ { Name = "repo"; Type = "OrderRepository" } ] ]
      Members = [ { Name = "PlaceOrder"; Kind = MemberKind.Method; Type = "Task"; Parameters = [ { Name = "id"; Type = "string" } ] } ]
      Dependencies = deps; Metrics = None }

let private resp name text : Descriptor =
    Responsibility { Description = text; ComponentName = name; ComponentSource = "Orders.cs"; App = ""; Tags = [] }

let private app =
    App.ofDescriptors
        [ AppDecl meta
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
    { Key = key; Name = name; Source = "Orders.cs"; Abstract = false; Line = line; Metrics = None }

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
          { From = service.Key; To = "Orders::global::Not.There"; Inherits = false } ] // an unknown node is dropped
      PoolKeys = []
      Shared = false }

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
    Assert.True((Index.tryFind ix "user:user_customer").IsSome)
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
    let ts = { typeGraph with Nodes = [ { Key = "src/orders.ts:123"; Name = "OrderService"; Source = "Orders.cs"; Abstract = false; Line = 3; Metrics = None } ]; Edges = [] }
    let ix = Index.ofGraph (Graph.ofApps Detail.Members [ app ]) [ ts ]
    Assert.Equal(3, (Index.tryFind ix "t:OrderService").Value.Line)

[<Fact>]
let ``A duplicate id gets ~2, ~3 in a fixed order`` () =
    let at source line key = { Key = key; Name = "Dup"; Source = source; Abstract = false; Line = line; Metrics = None }
    let nodes = [ at "b.cs" 1 "A::global::N.Dup"; at "a.cs" 9 "B::global::N.Dup"; at "a.cs" 2 "C::global::N.Dup" ]
    let g : Index.TypeGraph = { App = "Orders"; Nodes = nodes; Edges = [] ; PoolKeys = []; Shared = false }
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
let ``Uses carries the via`` () =
    let l = build () |> fun ix -> ix.Links |> List.find (fun l -> l.Kind = Index.Uses)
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
    Assert.True(has ix "user:user_customer" "app:shop_orders" Index.Collaborates)
    Assert.True(has ix "t:Shop.Orders.OrderController" "user:user_customer" Index.Collaborates)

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
let ``neighbours takes any depth (at least 1) and visits an entity once`` () =
    let ix = build ()
    let at d = (Index.neighbours ix "t:Shop.Orders.OrderController" Index.Out [ Index.References ] d).Value
    Assert.True((at 0).Branches.Head.Children.IsEmpty)
    let two = at 2
    Assert.Equal<string list>([ "t:Shop.Orders.OrderFacade" ], branchIds two)
    Assert.Equal<string list>([ "t:Shop.Orders.OrderService" ], two.Branches.Head.Children |> List.map (_.Entity.Id))
    // depth 2 stops before the third hop (the repository); depth 5 and AllDepth reach it
    Assert.True(two.Branches.Head.Children.Head.Children.IsEmpty)
    let five = at 5
    Assert.False(five.Branches.Head.Children.Head.Children.IsEmpty)
    let unlimited = at Index.AllDepth
    Assert.Equal(five, unlimited)
    // a cycle: both ways from the controller reach the facade only once, and the root never reappears
    let both = (Index.neighbours ix "t:Shop.Orders.OrderFacade" Index.Both [ Index.References; Index.Uses ] 2).Value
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
    Assert.Equal<string list>([ "user:user_customer" ], Index.filter ix (Some Index.User) None None None |> ids)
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
            let! a = sln |> Descriptors.getAnalysisWithOptions { Members = true; TypeGraph = true; Metrics = false } Roslyn.ReferenceOptions.none "" Descriptors.attributeNames
            let apps = [ App.ofDescriptors a.Descriptors |> App.withComponents a.Components ]
            let nodes, edges = a.TypeGraph.Value
            let ix = Index.ofGraph (Graph.ofApps Detail.Members apps) [ { App = "PaymentsApi"; Nodes = nodes; Edges = edges ; PoolKeys = []; Shared = false } ]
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
    let via = ix.Links |> List.find (fun l -> l.Kind = Index.Uses && l.From = "t:Example.PaymentsController" && l.To = "t:Example.VisaPaymentService")
    Assert.Equal<string list>([ "PaymentService"; "CardGateway" ], via.Via)
    Assert.True(ix.Links |> List.exists (fun l -> l.Kind = Index.Collaborates && l.From = "t:Example.VisaPaymentService"))
    Assert.True(ix.Links |> List.exists (fun l -> l.Kind = Index.Contains && l.To = "t:Example.CardGateway"))

// ---------------------------------------------------------------- impact (blast radius)

let private appOf name owner (collabs: (string * Direction) list) : App =
    let m = { meta with Name = name; Owner = owner; System = "Shop" }
    App.ofDescriptors
        [ yield AppDecl m
          for (target, dir) in collabs ->
              Collaborator { collaborator target "" dir "Svc" with Relationship = Relationship.Internal } ]

// Web -> Api -> Db; Web2 -> Api and Web2 -> Db; Anon (no owner) -> Db; Db -> Reports is declared upstream on Reports'
// side (Db depends on nothing there); Reports declares Db as upstream, so Db calls Reports.
let private impactIndex () =
    let apps =
        [ (let web = appOf "Web" "Team W" [ "Api", Direction.Downstream ] in { web with Collaborators = web.Collaborators @ [ person ] })
          appOf "Web2" "Team W" [ "Api", Direction.Downstream; "Db", Direction.Downstream ]
          appOf "Api" "Team A" [ "Db", Direction.Downstream ]
          appOf "Anon" "" [ "Db", Direction.Downstream ]
          appOf "Db" "Team D" []
          appOf "Reports" "Team R" [ "Db", Direction.Upstream ]
          { appOf "Reports2" "Team R" [] with Collaborators = [ person ] } ]
    let tg : Index.TypeGraph = { App = "Db"; Nodes = [ tnode "Db::global::Shop.Db.Store" "Store" 1 ]; Edges = [] ; PoolKeys = []; Shared = false }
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

[<Fact>]
let ``Impact never counts a user as an affected app or team`` () =
    let ix = impactIndex ()
    let r = (Index.impact ix "app:shop_reports").Value
    Assert.DoesNotContain(r.Affected, fun a -> a.Entity.Kind = Index.User)
    // an app only a person calls affects no app, and the person is reported apart
    let r2 = (Index.impact ix "app:shop_reports2").Value
    Assert.Empty(r2.Affected)
    Assert.Empty(r2.Teams)
    Assert.Equal<string list>([ "Customer" ], r2.Users |> List.map (fun u -> u.User.Name))
    Assert.Equal("Person", r2.Users.Head.User.AppKind)
    Assert.Equal("Reports2", r2.Users.Head.Uses.Name)

[<Fact>]
let ``Impact lists the users of an affected app once`` () =
    let ix = impactIndex ()
    // Customer uses Web, which is affected when Db goes down
    let u = (Index.impact ix "app:shop_db").Value.Users
    Assert.Equal<(string * string) list>([ "Customer", "Web" ], u |> List.map (fun x -> x.User.Name, x.Uses.Name))
    // Reports going down reaches Web through Db: the same user
    Assert.Equal(1, (Index.impact ix "app:shop_reports").Value.Users.Length)
    // nobody uses the apps below Anon
    Assert.Empty((Index.impact ix "app:shop_web").Value.Users |> List.filter (fun x -> x.Uses.Name <> "Web"))

[<Fact>]
let ``Impact on a system lists the users of its apps`` () =
    let ix = impactIndex ()
    let i = (Index.impact ix "sys:shop").Value
    Assert.Equal<string list>([ "Customer" ], i.Users |> List.map (fun u -> u.User.Name))

[<Fact>]
let ``Impact says who uses the app in every renderer`` () =
    let i = (Index.impact (impactIndex ()) "app:shop_reports2").Value
    let human = QueryText.Human.impact QueryText.Human.defaults i
    Assert.StartsWith("If Reports2 goes down: 0 apps, 0 teams affected; used by 1 user: Customer (Person)", human)
    Assert.DoesNotContain("Nothing depends on it", human)
    let compact = QueryText.Compact.impact i
    Assert.StartsWith("Reports2 down → 0 apps, 0 teams, 1 user", compact)
    Assert.Contains("users:\n  user:", compact)
    Assert.Contains("Customer  Person  uses Reports2", compact)
    Assert.DoesNotContain("nothing depends on it", compact)
    let json = QueryText.Json.impact i
    Assert.Contains("\"schema\": 1", json.Replace("\":1", "\": 1"))
    Assert.Contains("\"users\"", json)
    Assert.Contains("\"uses\"", json)

[<Fact>]
let ``Impact with no apps and no users says nothing depends on it`` () =
    let i = (Index.impact (impactIndex ()) "app:shop_web2").Value
    Assert.Empty(i.Users)
    Assert.Contains("Nothing depends on it.", QueryText.Human.impact QueryText.Human.defaults i)

[<Fact>]
let ``An app's summary is its own description, a responsibility only when it has none`` () =
    let described = Index.ofGraph (Graph.ofApps Detail.Members [ app ]) []
    let orders = described.Entities |> List.find (fun e -> e.Kind = Index.App && e.Name = "Orders")
    Assert.Equal("Takes orders", orders.Summary)
    Assert.Equal<string list>([ "Accepts orders"; "Prices and stores orders"; "Only known from a describe file" ], orders.Responsibilities)
    let bare = App.ofDescriptors [ AppDecl { meta with Description = "" }; resp "OrderController" "Accepts orders" ]
    let i = Index.ofGraph (Graph.ofApps Detail.Members [ bare ]) []
    Assert.Equal("Accepts orders", (i.Entities |> List.find (fun e -> e.Kind = Index.App)).Summary)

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

// ---------------------------------------------------------------- impact through events (ADR030)

// Pub publishes to Bus (a queue app); Sub1 and Sub2 consume from it; Ui calls Sub1; Caller calls Pub; Other publishes to a
// different queue Bus2 that nobody else uses. Relay consumes Bus and publishes to Topic, a broker that is only a collaborator
// (no app of its own); Sink consumes Topic; Dash calls Sink.
let private eventsApps (extra: (string * AppKind * (string * Interaction * string) list) list) =
    let app name kind (collabs: (string * Interaction * string) list) : App =
        let m = { meta with Name = name; Owner = name + " team"; System = "Shop"; Kind = kind }
        App.ofDescriptors
            [ yield AppDecl m
              for (target, interaction, what) in collabs ->
                  let direction = Interaction.direction interaction None Direction.Downstream
                  Collaborator { collaborator target "" direction "Svc" with DataDescription = what; Interaction = interaction; Relationship = Relationship.Internal } ]
    [ app "Bus" AppKind.Queue []
      app "Bus2" AppKind.Queue []
      app "Pub" AppKind.Api [ "Bus", Interaction.Publishes, "OrderPlaced" ]
      app "Sub1" AppKind.Worker [ "Bus", Interaction.Consumes, "orders" ]
      app "Sub2" AppKind.Worker [ "Bus", Interaction.Consumes, "the stream" ]
      app "Relay" AppKind.Worker [ "Bus", Interaction.Consumes, "orders"; "Topic", Interaction.Publishes, "receipts" ]
      app "Sink" AppKind.Worker [ "Topic", Interaction.Consumes, "receipts" ]
      app "Dash" AppKind.WebApp [ "Sink", Interaction.Unspecified, "Calls" ]
      app "Ui" AppKind.Api [ "Sub1", Interaction.Unspecified, "Calls" ]
      app "Caller" AppKind.Api [ "Pub", Interaction.Unspecified, "Calls" ]
      app "Other" AppKind.Api [ "Bus2", Interaction.Publishes, "changes" ] ]
    @ (extra |> List.map (fun (n, k, c) -> app n k c))

let private eventsIndex () = Index.ofGraph (Graph.ofApps Detail.Members (eventsApps [])) []

let private names (i: Index.Impact) = i.Affected |> List.map (fun a -> a.Entity.Name, a.Hop)

[<Fact>]
let ``Impact without events ignores who consumes what a publisher publishes`` () =
    let ix = eventsIndex ()
    Assert.Equal<(string * int) list>([ "Caller", 1 ], names (Index.impact ix "app:shop_pub").Value)

[<Fact>]
let ``Impact through events adds the consumers of what the publisher publishes to, and what depends on them`` () =
    let ix = eventsIndex ()
    let i = (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value
    Assert.Equal<(string * int) list>([ "Caller", 1; "Relay", 1; "Sub1", 1; "Sub2", 1; "Sink", 2; "Ui", 2; "Dash", 3 ], names i)
    // a consumer is not a publisher: nothing flows back to the publisher or to the other consumer
    let s = (Index.impactWith { ThroughEvents = true } ix "app:shop_sub1").Value
    Assert.Equal<(string * int) list>([ "Ui", 1 ], names s)

[<Fact>]
let ``The broker is the way through, never an affected app, whether it is an app of its own or only a collaborator`` () =
    let ix = eventsIndex ()
    let i = (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value
    let affected = i.Affected |> List.map (fun a -> a.Entity.Name)
    Assert.DoesNotContain("Bus", affected)
    Assert.DoesNotContain("Topic", affected)
    // Topic has no [App]: it exists as a node only because collaborators name it, and it has no AppKind at all
    Assert.Equal("", (Index.tryFind ix "app:shop_topic").Value.AppKind)
    let sink = i.Affected |> List.find (fun a -> a.Entity.Name = "Sink")
    Assert.Equal("Topic", sink.Queue.Value.Name)

[<Fact>]
let ``Impact through events names the broker and the publisher a consumer is reached from`` () =
    let ix = eventsIndex ()
    let i = (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value
    let by name = i.Affected |> List.find (fun a -> a.Entity.Name = name)
    let sub1 = by "Sub1"
    Assert.Equal("Pub", sub1.Needs.Name)
    Assert.Equal("Bus", sub1.Queue.Value.Name)
    Assert.Equal("orders", sub1.Link.Label)
    Assert.Equal("consumes", sub1.Link.Interaction)
    Assert.True((by "Caller").Queue.IsNone)
    Assert.Equal("Sub1", (by "Ui").Needs.Name)

[<Fact>]
let ``A consumer reached through events can itself publish, and the walk goes on from there`` () =
    let ix = eventsIndex ()
    let i = (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value
    let by name = i.Affected |> List.find (fun a -> a.Entity.Name = name)
    Assert.Equal((1, "Pub"), ((by "Relay").Hop, (by "Relay").Needs.Name))
    Assert.Equal((2, "Relay", "Topic"), ((by "Sink").Hop, (by "Sink").Needs.Name, (by "Sink").Queue.Value.Name))
    Assert.Equal((3, "Sink"), ((by "Dash").Hop, (by "Dash").Needs.Name))
    let r = (Index.impactWith { ThroughEvents = true } ix "app:shop_relay").Value
    Assert.Equal<(string * int) list>([ "Sink", 1; "Dash", 2 ], names r)
    // without events the same walk stops at the plain dependents
    Assert.Empty((Index.impact ix "app:shop_relay").Value.Affected)

[<Fact>]
let ``A publisher to a queue nobody consumes affects nothing, and the broker going down affects whoever uses it`` () =
    let ix = eventsIndex ()
    Assert.Empty((Index.impactWith { ThroughEvents = true } ix "app:shop_other").Value.Affected)
    let b = (Index.impact ix "app:shop_bus").Value
    Assert.Equal<(string * int) list>([ "Pub", 1; "Relay", 1; "Sub1", 1; "Sub2", 1; "Caller", 2; "Ui", 2 ], names b)

[<Fact>]
let ``A publisher and a consumer both use the broker, so uses and used-by read the same way for both`` () =
    let ix = eventsIndex ()
    let out (id: string) = (Index.links ix id).Out |> List.filter (fun (l, e) -> l.Kind = Index.Collaborates && e.Kind = Index.App) |> List.map (fun (l, e) -> e.Name, l.Interaction)
    let inn (id: string) = (Index.links ix id).In |> List.filter (fun (l, e) -> l.Kind = Index.Collaborates && e.Kind = Index.App) |> List.map (fun (l, e) -> e.Name, l.Interaction)
    Assert.Equal<(string * string) list>([ "Bus", "publishes" ], out "app:shop_pub")
    Assert.Equal<(string * string) list>([ "Bus", "consumes" ], out "app:shop_sub1")
    Assert.Equal<(string * string) list>([ "Bus", "consumes"; "Topic", "publishes" ], out "app:shop_relay")
    Assert.Empty(inn "app:shop_sub1" |> List.filter (fun (n, _) -> n = "Bus"))
    Assert.Equal<(string * string) list>([ "Pub", "publishes"; "Relay", "consumes"; "Sub1", "consumes"; "Sub2", "consumes" ], inn "app:shop_bus")

[<Fact>]
let ``Queue links that say neither publishes nor consumes are counted only when events are asked for`` () =
    let ix = Index.ofGraph (Graph.ofApps Detail.Members (eventsApps [ "Legacy", AppKind.Api, [ "Bus", Interaction.Unspecified, "Sends events" ] ])) []
    Assert.Equal(0, (Index.impact ix "app:shop_pub").Value.UnmarkedQueueLinks)
    Assert.Equal(1, (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value.UnmarkedQueueLinks)
    Assert.Equal(0, (Index.impactWith { ThroughEvents = true } (eventsIndex ()) "app:shop_pub").Value.UnmarkedQueueLinks)
    // and it is not guessed at: Legacy is not treated as a publisher
    let affected = (Index.impactWith { ThroughEvents = true } ix "app:shop_legacy").Value.Affected
    Assert.Empty affected

[<Fact>]
let ``A link to a queue with no interaction is plain, and the note says what to add`` () =
    let ix = Index.ofGraph (Graph.ofApps Detail.Members (eventsApps [ "Legacy", AppKind.Api, [ "Bus", Interaction.Unspecified, "Sends events" ] ])) []
    let text = QueryText.Compact.impact (Index.impactWith { ThroughEvents = true } ix "app:shop_pub").Value
    Assert.Contains("Note: 1 collaboration with a queue says neither publishes nor consumes", text)
    Assert.Contains("Interaction.Publishes", text)
    let plain = QueryText.Compact.impact (Index.impact ix "app:shop_pub").Value
    Assert.DoesNotContain("Note:", plain)

[<Fact>]
let ``An index written before the search mode existed loads as lexical`` () =
    let p = Index.persist "2026-01-01T00:00:00Z" [ "Orders.sln" ] "hybrid" [ app ] [ typeGraph ]
    let text = Index.encode p
    let old = System.Text.RegularExpressions.Regex.Replace(text, "\"search\":\\s*\"hybrid\",?", "")
    Assert.DoesNotContain("\"search\"", old)
    match Index.decode old with
    | Error e -> failwith e
    | Ok back -> Assert.Equal("lexical", back.Search)

// ---------------------------------------------------------------- what several collaborators say of one node

[<Fact>]
let ``Several collaborators naming one app or system are merged: the first of each field that says it, whichever declared first`` () =
    let app name collaborators =
        App.ofDescriptors [ yield AppDecl { meta with Name = name; Owner = "T" }; for c in collaborators -> Collaborator c ]
    // Ledger is declared in the own system by both apps, Shipping is another system named by both
    let ledgerBare = { collaborator "Ledger" "" Direction.Downstream "Svc" with Description = ""; Kind = AppKind.Unspecified }
    let ledgerFull = { ledgerBare with Owner = "Finance"; Kind = AppKind.Database; Tech = "Postgres"; Repository = "org/ledger" }
    let shippingBare = { collaborator "Carrier" "Logistics" Direction.Downstream "Svc" with Description = "" }
    let shippingOwned = { shippingBare with Owner = "Shipping Team" }
    let graph = Graph.ofApps Detail.Apps [ app "A" [ ledgerBare; shippingBare ]; app "B" [ ledgerFull; shippingOwned ] ]
    let node name = graph.Nodes |> List.find (fun n -> n.Name = name)
    // the owner of a later declaration is not lost
    Assert.Equal("Finance", (node "Ledger").Owner)
    Assert.Equal("Postgres", (node "Ledger").Tech)
    Assert.Equal("org/ledger", (node "Ledger").Repository)
    // a collaborator's Kind is the app's kind, so diagrams and queries can tell a database from a service
    Assert.Equal(AppKind.Database, (node "Ledger").AppKind)
    // a collaborator in another system gives that system its owner
    Assert.Equal("Shipping Team", (node "Logistics").Owner)

[<Fact>]
let ``The owner of a collaborator's system reaches the impact report instead of unknown`` () =
    let owned = { collaborator "Carrier" "Logistics" Direction.Downstream "Svc" with Owner = "Shipping Team" }
    let web = App.ofDescriptors [ AppDecl { meta with Name = "Web"; Owner = "Web Team" }; Collaborator owned ]
    let ix = Index.ofGraph (Graph.ofApps Detail.Apps [ web ]) []
    let i = (Index.impact ix "sys:logistics").Value
    Assert.Equal<(string * string list) list>([ "Web Team", [ "Web" ] ], i.Teams)
    // and the system itself, which shows up as a root, carries the owner
    Assert.Equal("Shipping Team", i.Root.Owner)

// ---------------------------------------------------------------- a collaborator that names no system

[<Fact>]
let ``A collaborator with no system is the app of that name, else a node of the owner's system`` () =
    let app name system collaborators =
        App.ofDescriptors [ yield AppDecl { meta with Name = name; System = system }; for c in collaborators -> Collaborator c ]
    let names (graph: Graph.Graph) = graph.Nodes |> List.filter (fun n -> n.Kind = Graph.NodeKind.App) |> List.map (fun n -> n.Name, n.Parent) |> List.sort
    let calls name = { collaborator name "" Direction.Downstream "Svc" with Relationship = Relationship.Internal }
    // one app of that name in another system: the collaborator is that app, not a second one in the owner's system
    let elsewhere = Graph.ofApps Detail.Apps [ app "Web" "Shop" [ calls "shipping" ]; app "Shipping" "Logistics" [] ]
    Assert.Equal<(string * string option) list>([ "Shipping", Some "logistics"; "Web", Some "shop" ], names elsewhere)
    Assert.Equal(1, elsewhere.Edges.Length)
    Assert.Equal("logistics_shipping", elsewhere.Edges.Head.To)
    // an app of that name in the owner's own system wins over one elsewhere
    let both = Graph.ofApps Detail.Apps [ app "Web" "Shop" [ calls "Shipping" ]; app "Shipping" "Shop" []; app "Shipping" "Logistics" [] ]
    Assert.Equal("shop_shipping", both.Edges.Head.To)
    // no such app in the analysis (it is in another repository): a node of the owner's system, as it was
    let absent = Graph.ofApps Detail.Apps [ app "Web" "Shop" [ calls "Shipping" ] ]
    Assert.Equal<(string * string option) list>([ "Shipping", Some "shop"; "Web", Some "shop" ], names absent)
    // several apps of that name, none in the owner's system: ambiguous, so the owner's system as before
    let several = Graph.ofApps Detail.Apps [ app "Web" "Shop" [ calls "Shipping" ]; app "Shipping" "A" []; app "Shipping" "B" [] ]
    Assert.Equal("shop_shipping", several.Edges.Head.To)
    // an external collaborator is still in "External", and a collaborator that sets a system keeps it
    let external = { calls "Shipping" with Relationship = Relationship.External }
    let set = { calls "Shipping" with System = "Mine" }
    let kept = Graph.ofApps Detail.Apps [ app "Web" "Shop" [ external; set ]; app "Shipping" "Logistics" [] ]
    Assert.Contains(kept.Nodes, fun n -> n.Id = "external")
    Assert.Contains(kept.Nodes, fun n -> n.Id = "mine")
