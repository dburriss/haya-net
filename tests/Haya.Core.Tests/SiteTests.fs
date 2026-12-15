module SiteTests

#nowarn "44"

open Haya.Core
open Haya.Core.Analysis
open Haya.Core.SiteModel
open Haya.Roslyn
open Xunit

// The site (Site*.fs, ADR033): routes, pages as html and json, and negotiation.

let private explorer = "<html>EXPLORER</html>"

let private appOf name system owner tech : App =
    let meta : AppDescriptor =
        { Name = name; Description = ""; System = system; Repository = ""; Owner = owner; Tech = tech; Kind = AppKind.Api
          Lifecycle = ""; Tier = ""; Tags = [] }
    App.ofDescriptors [ AppDecl meta ]

let private indexOf (apps: App list) = Index.ofGraph (Graph.ofApps Detail.Members apps) []

let private paths (rs: Route list) = rs |> List.map (_.Path)

let private page (rs: Route list) (path: string) = (rs |> List.find (fun r -> r.Path = path)).Page

let private html (rs: Route list) path = Site.render explorer Site.Html (page rs path)

// ---------------------------------------------------------------- the example solutions

let private fromSolution (path: string) (members: bool) =
    task {
        let! sln = path |> Roslyn.openSolutionWith [ "Configuration", DescriptorTests.configuration ]
        return! sln |> Descriptors.getAnalysisWithOptions { Members = members; TypeGraph = false; Metrics = false } Roslyn.ReferenceOptions.none "" Descriptors.attributeNames
    } |> Async.AwaitTask |> Async.RunSynchronously

let private exampleRoutes =
    lazy (
        let a = fromSolution "../../../../../examples/dotnet/Example.sln" true
        Site.routes (indexOf [ App.ofDescriptors a.Descriptors |> App.withComponents a.Components ]))

// the example as the tool reads it: PaymentsApi and ReceiptWorker, the apps of the two projects (ADR027)
let private exampleAppRoutes =
    lazy (
        let a = fromSolution "../../../../../examples/dotnet/Example.sln" true
        let apps, _ = Partition.apps a.Projects a.Components
        Site.routes (indexOf (apps |> List.map (_.App))))

let private monorepoRoutes =
    lazy (
        let a = fromSolution "../../../../../examples/monorepo/dotnet/Monorepo.sln" true
        let apps, _ = Partition.apps a.Projects a.Components
        Site.routes (indexOf (apps |> List.map (_.App))))

[<Fact>]
let ``The dotnet example has its overview, lists, apps and explorer`` () =
    let ps = paths exampleRoutes.Value
    Assert.Contains("index.html", ps)
    Assert.Contains("owners/index.html", ps)
    Assert.Contains("systems/index.html", ps)
    Assert.Equal("explorer/index.html", List.last ps)
    Assert.Contains(ps, fun p -> p.StartsWith "apps/" && p.EndsWith "/index.html")
    Assert.Equal(ps.Length, (List.distinct ps).Length)

[<Fact>]
let ``Only owners with apps have a page; the others are plain text`` () =
    let rs = exampleRoutes.Value
    match page rs "owners/index.html" with
    | OwnerList rows ->
        Assert.NotEmpty rows
        Assert.All(rows, fun r -> Assert.True(r.Apps > 0, r.Name + " has no apps"))
        Assert.All(rows, fun r -> Assert.Contains(r.Path, paths rs))
    | other -> failwithf "unexpected %A" other
    let ownerPages = paths rs |> List.filter (fun p -> p.StartsWith "owners/" && p <> "owners/index.html")
    match page rs "owners/index.html" with
    | OwnerList rows -> Assert.Equal(rows.Length, ownerPages.Length)
    | _ -> ()

[<Fact>]
let ``The explorer page has the site's nav above the viewer, with its search data inlined`` () =
    let viewer = "<!doctype html>\n<html>\n<head>\n<title>T</title>\n</head>\n<body>\n<div id=\"app\">VIEWER</div>\n<script>var x;</script>\n</body>\n</html>\n"
    let out = Site.files viewer (indexOf [ appOf "Orders" "Shop" "Team" "" ]) |> List.find (fun (p, _) -> p = "explorer/index.html") |> snd
    Assert.Contains("<span class=\"brand\">Haya</span>", out)
    Assert.Contains("<a class=\"item\" href=\"../index.html\">Overview</a>", out)
    Assert.Contains("<a class=\"item\" href=\"../owners/index.html\">Owners</a>", out)
    Assert.Contains("<a class=\"item\" href=\"../systems/index.html\">Systems</a>", out)
    Assert.Contains("<a class=\"item\" href=\"../capabilities/index.html\">Capabilities</a>", out)
    Assert.Contains("<a class=\"item\" href=\"../explorer/index.html\" aria-current=\"page\">Explorer</a>", out)
    Assert.Contains("id=\"site-search\"", out)
    Assert.Contains("<body data-root=\"../\">", out)
    // the search data and script are inline (the viewer's CSP blocks assets and fetch), before the viewer's own script
    Assert.Contains("window.HAYA_SEARCH = ", out)
    Assert.Contains("\"Orders\"", out)
    Assert.DoesNotContain("src=\"", out)
    Assert.Contains(SiteTheme.navCss, out)
    Assert.True(out.IndexOf "window.HAYA_SEARCH" < out.IndexOf "getElementById(\"site-search\")")
    // the nav is above the viewer, which is still there with its own script
    Assert.True(out.IndexOf "id=\"site-search\"" < out.IndexOf "<div id=\"app\">VIEWER</div>")
    Assert.Contains("<script>var x;</script>", out)

[<Fact>]
let ``The explorer html without a body and app to anchor on is returned unchanged`` () =
    Assert.Equal("<html>EXPLORER</html>", SiteHtml.explorerPage "window.HAYA_SEARCH = {};\n" "<html>EXPLORER</html>")
    let files = Site.files explorer (indexOf [])
    Assert.Equal("<html>EXPLORER</html>", files |> List.find (fun (p, _) -> p = "explorer/index.html") |> snd)

[<Fact>]
let ``Normal pages still carry the nav styles that the explorer inlines`` () =
    Assert.Contains(SiteTheme.navCss, SiteTheme.css)
    let files = Site.files explorer (indexOf [ appOf "Orders" "Shop" "Team" "" ])
    Assert.Contains(SiteTheme.navCss, files |> List.find (fun (p, _) -> p = "assets/style.css") |> snd)
    Assert.Contains("<nav class=\"nav\">", files |> List.find (fun (p, _) -> p = "index.html") |> snd)

[<Fact>]
let ``The monorepo has three apps in one system`` () =
    let ps = paths monorepoRoutes.Value
    let appPaths = ps |> List.filter (fun p -> p.StartsWith "apps/")
    Assert.Equal(3, appPaths.Length)
    Assert.Equal(3, (List.distinct appPaths).Length)
    let files = Site.files explorer (indexOf [])
    Assert.NotEmpty files

// ---------------------------------------------------------------- the hand made index

let private shop =
    lazy (
        Site.routes (
            indexOf
                [ appOf "Orders" "Shop" "Orders Team" ".NET"
                  appOf "Basket" "Shop" "Orders Team" "Go"
                  appOf "Mail" "Shop" "" "" ]))

[<Fact>]
let ``An owner page has a table of its apps`` () =
    let h = html shop.Value "owners/orders-team/index.html"
    Assert.Contains("<th>Name</th><th>System</th><th>Tech</th><th>Kind</th><th>Tier</th><th>Lifecycle</th><th>Repository</th>", h)
    Assert.Contains("../../apps/shop/orders/index.html", h)
    Assert.Contains("../../apps/shop/basket/index.html", h)
    Assert.DoesNotContain("Mail", h.Substring(h.IndexOf "<main>"))

[<Fact>]
let ``Empty metadata is blank, not a placeholder`` () =
    let h = html shop.Value "apps/shop/mail/index.html"
    Assert.DoesNotContain("Unowned", h)
    Assert.DoesNotContain("<dt>Owner</dt>", h)
    Assert.DoesNotContain("<dt>Tech</dt>", h)
    Assert.DoesNotContain("<dt>Tier</dt>", h)
    Assert.Contains("<dt>System</dt>", h)

[<Fact>]
let ``Names are escaped in html`` () =
    let name = "<b>&\"'"
    let rs = Site.routes (indexOf [ appOf name "Shop" name name ])
    let all = rs |> List.map (fun r -> Site.render explorer Site.Html r.Page) |> String.concat "\n"
    Assert.DoesNotContain("<b>", all)
    Assert.Contains("&lt;b&gt;&amp;&quot;&#39;", all)

// ---------------------------------------------------------------- the CRC tables of an app page

let private resp desc comp source : Descriptor =
    Responsibility { Description = desc; ComponentName = comp; ComponentSource = source; Tags = []; App = "" }

let private collab name system tech desc comp source : Descriptor =
    Collaborator
        { Direction = Direction.Downstream; Interaction = Interaction.Unspecified; Tech = tech; Protocol = ""; DataDescription = ""
          Description = desc; Name = name; System = system; Relationship = Relationship.External; ComponentName = comp
          ComponentSource = source; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; Tags = []; App = ""; Responsibilities = [] }

let private appMeta name : Descriptor =
    AppDecl { Name = name; Description = ""; System = "Shop"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Api
              Lifecycle = ""; Tier = ""; Tags = [] }

let private crcRoutes =
    lazy (
        let orders =
            App.ofDescriptors
                [ appMeta "Orders"
                  resp "Takes orders" "OrderService" "src/OrderService.cs"
                  resp "Charges cards" "PaymentClient" "src/PaymentClient.cs"
                  resp "Charges cards" "OrderService" "src/OrderService.cs"
                  collab "Billing" "Shop" "Go" "Bills customers" "PaymentClient" "src/PaymentClient.cs"
                  collab "Billing" "Shop" "" "" "OrderService" "src/OrderService.cs"
                  collab "Mailer" "<Mail>" "" "" "OrderService" "src/OrderService.cs" ]
            |> App.withComponents []
        let billing = App.ofDescriptors [ AppDecl { Name = "Billing"; Description = "Bills customers"; System = "Shop"; Repository = ""; Owner = ""; Tech = "Go"; Kind = AppKind.Api; Lifecycle = ""; Tier = ""; Tags = [] } ]
        Site.routes (indexOf [ orders; billing ]))

let private appHtml = lazy (html crcRoutes.Value "apps/shop/orders/index.html")

[<Fact>]
let ``The app page has a responsibilities table in CRC order`` () =
    let h = appHtml.Value
    Assert.Contains("<th>Responsibility</th><th>Component</th>", h)
    Assert.True(h.IndexOf "Takes orders" < h.IndexOf "Charges cards")
    // one row per description, listing every component that carries it
    Assert.Equal(1, (h.Split "Charges cards").Length - 1)
    Assert.Contains("OrderService <span class=\"muted\">src/OrderService.cs</span><br>PaymentClient", h)
    Assert.Contains("<table class=\"sortable\">", h)

[<Fact>]
let ``The app page has a collaborators table with the collaborator's tech`` () =
    let h = appHtml.Value
    Assert.Contains("<th>Collaborator</th><th>Component</th><th>Tech</th><th>Description</th>", h)
    Assert.Contains("<a href=\"../../../apps/shop/billing/index.html\">Billing</a></td><td>", h)
    Assert.Contains("<td>Go</td><td>Bills customers</td>", h)
    Assert.DoesNotContain("<h3>", h)

[<Fact>]
let ``A collaborator that is a system links to it, is escaped and has blank tech`` () =
    let h = appHtml.Value
    Assert.Contains("systems/", h.Substring(h.IndexOf "&lt;Mail&gt;" - 80))
    Assert.Contains("&lt;Mail&gt;</a></td>", h)
    Assert.DoesNotContain("<Mail>", h)
    Assert.Contains("<td></td><td></td></tr>", h)

[<Fact>]
let ``The app json has responsibilities and collaborators`` () =
    let json = Site.render explorer Site.Json (page crcRoutes.Value "apps/shop/orders/index.html")
    Assert.Contains("\"responsibilities\"", json)
    Assert.Contains("\"description\": \"Takes orders\"", json)
    Assert.Contains("\"collaborators\"", json)
    Assert.Contains("\"tech\": \"Go\"", json)
    Assert.DoesNotContain("\"components\": [\n    {\n      \"name\": \"OrderService\",\n      \"responsibilities\"", json)

[<Fact>]
let ``An app with no responsibilities or collaborators has no CRC tables`` () =
    let h = html shop.Value "apps/shop/mail/index.html"
    Assert.DoesNotContain("<h2>Responsibilities</h2>", h)
    Assert.DoesNotContain("<h2>Collaborators</h2>", h)

[<Fact>]
let ``Names that slug alike get a suffix and stay distinct`` () =
    let m = SiteModel.slugs [ "k2", "A B"; "k1", "a-b"; "k3", "a b" ]
    Assert.Equal<string list>([ "a-b"; "a-b-2"; "a-b-3" ], [ m["k2"]; m["k3"]; m["k1"] ])
    Assert.Equal("x", SiteModel.slug "???")
    let rs = Site.routes (indexOf [ appOf "X" "Shop" "A B" ""; appOf "Y" "Shop" "a-b" "" ])
    let owners = paths rs |> List.filter (fun p -> p.StartsWith "owners/" && p <> "owners/index.html")
    Assert.Equal<string list>([ "owners/a-b-2/index.html"; "owners/a-b/index.html" ], List.sort owners)

[<Fact>]
let ``Html pages have the nav and links relative to their depth`` () =
    let h = html shop.Value "apps/shop/orders/index.html"
    Assert.Contains("<nav", h)
    Assert.Contains("href=\"../../../index.html\"", h)
    Assert.Contains("href=\"../../../owners/index.html\"", h)
    Assert.Contains("href=\"../../../systems/index.html\"", h)
    Assert.Contains("href=\"../../../explorer/index.html\"", h)
    Assert.Contains("href=\"../../../capabilities/index.html\"", h)
    Assert.Contains("href=\"../../../assets/style.css\"", h)
    Assert.Contains("explorer/index.html#show=", h)
    let top = html shop.Value "index.html"
    Assert.Contains("href=\"assets/style.css\"", top)

[<Fact>]
let ``The explorer page is the explorer html`` () =
    Assert.Equal(explorer, html shop.Value "explorer/index.html")

[<Fact>]
let ``files has both formats and the assets`` () =
    let fs = Site.files explorer (indexOf [ appOf "Orders" "Shop" "Team" "" ]) |> List.map fst
    Assert.Contains("index.json", fs)
    Assert.Contains("owners/team/index.json", fs)
    Assert.Contains("assets/style.css", fs)
    Assert.Contains("assets/app.js", fs)
    Assert.Contains("assets/search.json", fs)
    let json = Site.render explorer Site.Json (page shop.Value "index.html")
    Assert.Contains("\"version\": \"0.1\"", json)

// ---------------------------------------------------------------- capabilities

let private capRoutes =
    lazy (
        let orders =
            App.ofDescriptors
                [ appMeta "Orders"
                  resp "Charges cards" "PaymentClient" "src/PaymentClient.cs"
                  resp "Takes <orders>" "OrderService" "" ]
            |> App.withComponents []
        let billing =
            App.ofDescriptors [ appMeta "Billing"; resp "  charges CARDS " "Charger" "src/Charger.cs" ] |> App.withComponents []
        let nopage = App.ofDescriptors [ appMeta "Zed" ] |> App.withComponents []
        Site.routes (indexOf [ orders; billing; nopage ]))

let private capHtml = lazy (html capRoutes.Value "capabilities/index.html")

[<Fact>]
let ``Only the capabilities table is always filterable`` () =
    Assert.Contains("<table class=\"sortable\" data-filter=\"always\">", capHtml.Value)
    Assert.DoesNotContain("data-filter", html exampleRoutes.Value "owners/index.html")
    Assert.Contains("data-filter", SiteTheme.js)
    Assert.Contains("\"always\"", SiteTheme.js)

[<Fact>]
let ``A single capability still gets the always-filter marker`` () =
    let rs = Site.routes (indexOf [ App.ofDescriptors [ appMeta "Orders"; resp "  charges CARDS " "Charger" "src/Charger.cs" ] |> App.withComponents [] ])
    Assert.Contains("data-filter=\"always\"", html rs "capabilities/index.html")

[<Fact>]
let ``The capabilities page is a route before the explorer and in the nav`` () =
    let ps = paths capRoutes.Value
    Assert.Contains("capabilities/index.html", ps)
    Assert.Equal("explorer/index.html", List.last ps)
    let top = html capRoutes.Value "index.html"
    Assert.True(top.IndexOf "systems/index.html" < top.IndexOf "capabilities/index.html")
    Assert.True(top.IndexOf "capabilities/index.html\">Capabilities" < top.IndexOf "explorer/index.html\">Explorer")
    Assert.Contains("aria-current=\"page\">Capabilities", capHtml.Value)
    Assert.Contains("<span class=\"n\">2</span>capabilities", top)

[<Fact>]
let ``A capability is one row per text ignoring case, with its apps linked`` () =
    let h = capHtml.Value
    Assert.Contains("<th>Capability</th><th>System</th><th>Application</th>", h)
    // first spelling in app name order (Billing before Orders), trimmed; one row
    Assert.Equal(1, (h.ToLowerInvariant().Split("charges cards")).Length - 1)
    Assert.Contains("<td><a href=\"../capabilities/charges-cards/index.html\">charges CARDS</a></td>", h)
    Assert.Contains("<td><a href=\"../systems/shop/index.html\">Shop</a><br><a href=\"../systems/shop/index.html\">Shop</a></td><td><a href=\"../apps/shop/billing/index.html\">Billing</a><br><a href=\"../apps/shop/orders/index.html\">Orders</a></td>", h)
    // rows by text
    Assert.True(h.IndexOf "charges CARDS" < h.IndexOf "Takes &lt;orders&gt;")
    Assert.DoesNotContain("<orders>", h)
    Assert.DoesNotContain("Zed", h.Substring(h.IndexOf "<main>"))

[<Fact>]
let ``The capabilities json and search item`` () =
    let json = Site.render explorer Site.Json (page capRoutes.Value "capabilities/index.html")
    Assert.Contains("\"kind\": \"capabilities\"", json)
    Assert.Contains("\"version\": \"0.1\"", json)
    Assert.Contains("\"name\": \"charges CARDS\"", json)
    Assert.Contains("\"id\": \"charges-cards\"", json)
    Assert.Contains("\"url\": \"apps/shop/billing/index.html\"", json)
    Assert.Contains("\"system\": \"Shop\"", json)
    let overview = Site.render explorer Site.Json (page capRoutes.Value "index.html")
    Assert.Contains("\"capabilities\": 2", overview)
    let search = Site.files explorer (indexOf [ App.ofDescriptors [ appMeta "Orders"; resp "Takes orders" "S" "" ] |> App.withComponents [] ]) |> List.find (fun (p, _) -> p = "assets/search.json") |> snd
    Assert.Contains("\"kind\": \"capability\"", search)
    Assert.Contains("\"name\": \"Takes orders\"", search)
    Assert.Contains("\"url\": \"capabilities/takes-orders/index.html\"", search)

[<Fact>]
let ``Each capability has a page of its own, listed in the capabilities json`` () =
    let ps = paths capRoutes.Value
    Assert.Contains("capabilities/charges-cards/index.html", ps)
    Assert.Contains("capabilities/takes-orders/index.html", ps)
    Assert.Equal("explorer/index.html", List.last ps)
    let h = html capRoutes.Value "capabilities/charges-cards/index.html"
    Assert.Contains("<h1>charges CARDS</h1>", h)
    Assert.Contains("aria-current=\"page\">Capabilities", h)
    Assert.Contains("<a href=\"../../apps/shop/billing/index.html\">Billing</a>", h)
    let json = Site.render explorer Site.Json (page capRoutes.Value "capabilities/charges-cards/index.html")
    Assert.Contains("\"kind\": \"capability\"", json)
    Assert.Contains("\"url\": \"capabilities/charges-cards/index.html\"", Site.render explorer Site.Json (page capRoutes.Value "capabilities/index.html"))

[<Fact>]
let ``A capability page escapes its text`` () =
    let h = html capRoutes.Value "capabilities/takes-orders/index.html"
    Assert.Contains("<h1>Takes &lt;orders&gt;</h1>", h)
    Assert.DoesNotContain("<orders>", h)

[<Fact>]
let ``Without class dependencies a capability page says so and shows no flow`` () =
    let h = html capRoutes.Value "capabilities/charges-cards/index.html"
    Assert.Contains("--detail members", h)
    Assert.Contains("No incoming or outgoing calls are declared", h)
    Assert.DoesNotContain("<svg", h)
    let json = Site.render explorer Site.Json (page capRoutes.Value "capabilities/charges-cards/index.html")
    Assert.Contains("\"callGraph\": false", json)

let private orderFlow = lazy (page exampleAppRoutes.Value "capabilities/handles-order-processing/index.html")

let private flowOfOrders () =
    match orderFlow.Value with
    | CapabilityDetail c -> List.exactlyOne c.Flows
    | p -> failwithf "not a capability page: %A" p

[<Fact>]
let ``A capability's flow follows the call graph from callers to callees`` () =
    let f = flowOfOrders ()
    Assert.True(f.CallGraph)
    let named kind = f.Nodes |> List.filter (fun n -> n.Kind = kind) |> List.map (_.Name) |> List.sort
    // collaborators that name this capability; the Support Agent and Shopper App serve other capabilities (ADR045)
    Assert.Equal<string list>([ "Customer"; "WebShop" ], named "caller")
    Assert.Equal<string list>([ "CreditCardPaymentUsecase" ], named "carrier")
    // the classes of PaymentsApi, and (through the event it publishes) of ReceiptWorker
    Assert.Equal<string list>(
        [ "CustomerPayment"; "PaymentCompletedListener"; "PaymentEventPublisher"; "PaymentsController"; "ReceiptSender"; "ShippingService"; "VisaPaymentService" ],
        named "class")
    Assert.Equal<string list>([ "Email"; "Payment Events"; "Shipping"; "VISA" ], named "callee")
    // left to right: callers, entry classes, the carrier, the classes it reaches, callees
    let column kind = f.Nodes |> List.filter (fun n -> n.Kind = kind) |> List.map (_.Column) |> List.distinct |> List.sort
    Assert.Equal<int list>([ 0 ], column "caller")
    Assert.Equal<int list>([ 2 ], column "carrier")
    // PaymentsApi's callees, then what the event leads to: the listener, the sender it uses, and the email system it calls
    Assert.Equal<int list>([ 4; 7 ], column "callee")
    let node name = f.Nodes |> List.find (fun n -> n.Name = name)
    Assert.Equal("ReceiptWorker", (node "PaymentCompletedListener").App)
    Assert.Equal("PaymentsApi", (node "PaymentEventPublisher").App)
    Assert.True((node "Payment Events").Column < (node "PaymentCompletedListener").Column)
    Assert.True((node "ReceiptSender").Column < (node "Email").Column)
    Assert.Contains(f.Edges, fun e -> e.Event && e.From.EndsWith "PaymentEventPublisher" && e.To.StartsWith "out:" && e.Label = "PaymentCompleted")
    // the unannotated types in between label the hop
    Assert.Contains(f.Edges, fun e -> e.Label = "via CardGateway")
    Assert.Contains(f.Edges, fun e -> e.Label = "via IPaymentFlow, CardPaymentFlow")
    Assert.Contains(f.Edges, fun e -> e.Label = "Process payment")

[<Fact>]
let ``A capability page embeds the flow for the script and lists the same calls`` () =
    let h = Site.render explorer Site.Html orderFlow.Value
    Assert.Contains("<div class=\"flow-view\"", h)
    Assert.Contains("<script type=\"application/json\" class=\"flow-data\">", h)
    Assert.Contains("\"entity\": \"class\"", h)
    Assert.Contains("<li>CreditCardPaymentUsecase &rarr; VisaPaymentService <span class=\"muted\">via CardGateway</span></li>", h)
    Assert.DoesNotContain("--detail members", h)
    // the same bytes each time
    Assert.Equal(h, Site.render explorer Site.Html orderFlow.Value)

// ---------------------------------------------------------------- flows across apps and systems (ADR043)

let private crossDescriptor name system direction desc comp source : Descriptor =
    Collaborator
        { Direction = direction; Interaction = Interaction.Unspecified; Tech = ""; Protocol = ""; DataDescription = desc
          Description = ""; Name = name; System = system; Relationship = Relationship.Internal; ComponentName = comp
          ComponentSource = source; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; Tags = []; App = ""; Responsibilities = [] }

let private withResponsibilities (rs: string list) (d: Descriptor) =
    match d with
    | Collaborator c -> Collaborator { c with Responsibilities = rs }
    | other -> other

/// A collaborator that names the responsibilities it uses or serves; one that names none is not drawn in a flow (ADR045).
let private linked (rs: string list) name system direction desc comp source =
    crossDescriptor name system direction desc comp source |> withResponsibilities rs

let private classOf name source (uses: (string * string) list) : ComponentDetail =
    { Name = name; Source = source; Constructors = []; Members = []; Metrics = None
      Dependencies = uses |> List.map (fun (n, s) -> { Name = n; Source = s; Via = [] }) }

let private crossAppsWith (callsBack: bool) =
    let meta name system : Descriptor =
        AppDecl { Name = name; Description = ""; System = system; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Api
                  Lifecycle = ""; Tier = ""; Tags = [] }
    let shopDescriptors =
            [ meta "Shop Web" "Shop"
              linked [ "Takes orders" ] "Browser" "Shop" Direction.Upstream "Places order" "OrderController" "web/c.cs"
              resp "Takes orders" "OrderService" "web/s.cs"
              linked [ "Books a courier" ] "Shipping Service" "Shipping" Direction.Downstream "Ship order" "OrderService" "web/s.cs" ]
            @ (if callsBack then [ crossDescriptor "Shipping Service" "Shipping" Direction.Upstream "Delivered" "OrderService" "web/s.cs" ] else [])
    let shop =
        App.ofDescriptors shopDescriptors
        |> App.withComponents [ classOf "OrderController" "web/c.cs" [ "OrderService", "web/s.cs" ]; classOf "OrderService" "web/s.cs" [] ]
    let shippingDescriptors =
            [ meta "Shipping Service" "Shipping"
              crossDescriptor "Shop Web" "Shop" Direction.Upstream "Ship order" "ShipHandler" "ship/h.cs"
              resp "Books a courier" "Courier" "ship/k.cs"
              linked [ "Books a courier" ] "Carrier API" "Carriers" Direction.Downstream "Book" "Courier" "ship/k.cs" ]
            @ (if callsBack then [ linked [ "Takes orders" ] "Shop Web" "Shop" Direction.Downstream "Delivered" "Courier" "ship/k.cs" ] else [])
    let shipping =
        App.ofDescriptors shippingDescriptors
        |> App.withComponents [ classOf "ShipHandler" "ship/h.cs" [ "Courier", "ship/k.cs" ]; classOf "Courier" "ship/k.cs" [] ]
    Site.routes (indexOf [ shop; shipping ])

let private crossApps () = crossAppsWith false

let private flowOfTakesOrders (rs: Route list) =
    match page rs "capabilities/takes-orders/index.html" with
    | CapabilityDetail c -> List.exactlyOne c.Flows
    | p -> failwithf "not a capability page: %A" p

[<Fact>]
let ``A flow continues into the app that a collaborator names, across systems`` () =
    let rs = crossApps ()
    let f = flowOfTakesOrders rs
    let named kind = f.Nodes |> List.filter (fun n -> n.Kind = kind) |> List.map (_.Name) |> List.sort
    Assert.Equal<string list>([ "Browser" ], named "caller")
    // the carrier, then the class of the other app that carries the named responsibility
    Assert.Equal<string list>([ "OrderService" ], named "carrier")
    Assert.Equal<string list>([ "Courier"; "OrderController" ], named "class")
    Assert.Equal<string list>([ "Carriers"; "Shipping Service" ], named "callee")
    let column name = (f.Nodes |> List.find (fun n -> n.Name = name)).Column
    Assert.True(column "OrderService" < column "Shipping Service")
    Assert.True(column "Shipping Service" < column "Courier")
    Assert.True(column "Courier" < column "Carriers")
    Assert.Equal("Shipping Service", (f.Nodes |> List.find (fun n -> n.Name = "Courier")).App)
    Assert.Contains(f.Edges, fun e -> e.From.StartsWith "out:" && e.To.EndsWith "Courier" && e.Label = "Ship order")
    // the page says which app each class is in
    let h = Site.render explorer Site.Html (page rs "capabilities/takes-orders/index.html")
    Assert.Contains("\"app\": \"Shipping Service\"", h)
    Assert.Contains("\"system\": ", h)

// ---------------------------------------------------------------- explicit responsibility links (ADR045)

/// Shop Web takes orders and calls Payments Service, which has two entry classes that both name Shop Web. `downstream` is what
/// the call names (on Shop Web's collaborator), `refundUpstream` what RefundHandler's upstream collaborator names.
let private paymentApps (downstream: string list) (refundUpstream: string list) =
    let meta name system : Descriptor =
        AppDecl { Name = name; Description = ""; System = system; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Api
                  Lifecycle = ""; Tier = ""; Tags = [] }
    let shop =
        App.ofDescriptors
            [ meta "Shop Web" "Shop"
              resp "Takes orders" "OrderService" "web/s.cs"
              crossDescriptor "Payments Service" "Payments" Direction.Downstream "Charge" "OrderService" "web/s.cs" |> withResponsibilities downstream ]
        |> App.withComponents [ classOf "OrderService" "web/s.cs" [] ]
    let payments =
        App.ofDescriptors
            [ meta "Payments Service" "Payments"
              resp "Takes payment" "CardHandler" "pay/c.cs"
              resp "Refunds payment" "RefundHandler" "pay/r.cs"
              crossDescriptor "Shop Web" "Shop" Direction.Upstream "Charge" "CardHandler" "pay/c.cs"
              crossDescriptor "Shop Web" "Shop" Direction.Upstream "Refund" "RefundHandler" "pay/r.cs" |> withResponsibilities refundUpstream ]
        |> App.withComponents [ classOf "CardHandler" "pay/c.cs" []; classOf "RefundHandler" "pay/r.cs" [] ]
    Site.routes (indexOf [ shop; payments ])

let private entered (rs: Route list) =
    (flowOfTakesOrders rs).Nodes |> List.filter (fun n -> n.Kind = "carrier" && n.App = "Payments Service") |> List.map (_.Name) |> List.sort

let private classesOfPayments (rs: Route list) =
    (flowOfTakesOrders rs).Nodes |> List.filter (fun n -> n.App = "Payments Service") |> List.map (_.Name) |> List.sort

[<Fact>]
let ``A downstream link naming no responsibility is not drawn`` () =
    let rs = paymentApps [] []
    let f = flowOfTakesOrders rs
    Assert.Equal<string list>([], classesOfPayments rs)
    Assert.DoesNotContain(f.Nodes, fun n -> n.Kind = "callee")
    Assert.Empty(f.Edges |> List.filter (fun e -> e.From.StartsWith "out:" || e.To.StartsWith "out:"))

[<Fact>]
let ``A downstream link naming a responsibility enters only the classes that carry it`` () =
    let rs = paymentApps [ " takes PAYMENT " ] []
    let f = flowOfTakesOrders rs
    Assert.Equal<string list>([ "CardHandler" ], classesOfPayments rs)
    // the entry is the carrier, whatever the upstream naming; the text shows on the edge
    let edge = f.Edges |> List.find (fun e -> e.From.StartsWith "out:" && e.To.EndsWith "CardHandler")
    Assert.Equal<string list>([ " takes PAYMENT " ], edge.Responsibilities)
    Assert.Equal("Charge", edge.Label)
    let h = Site.render explorer Site.Html (page rs "capabilities/takes-orders/index.html")
    Assert.Contains("for  takes PAYMENT ", h)
    Assert.Contains("responsibilities", h.Substring(h.IndexOf "flow-data"))

[<Fact>]
let ``A downstream link enters a class that does not name the caller`` () =
    // the carrier of the named responsibility has no upstream collaborator at all: the explicit link still reaches it
    let rs = paymentApps [ "Refunds payment" ] []
    Assert.Equal<string list>([ "RefundHandler" ], classesOfPayments rs)

[<Fact>]
let ``An upstream list on the target does not widen what a downstream link enters`` () =
    // RefundHandler names the drawn capability upstream, but the downstream link names only Takes payment
    let rs = paymentApps [ "Takes payment" ] [ "takes orders" ]
    Assert.Equal<string list>([ "CardHandler" ], classesOfPayments rs)

[<Fact>]
let ``A downstream link naming a responsibility the callee does not carry draws the callee but enters no class`` () =
    let rs = paymentApps [ "Does something else" ] []
    Assert.Equal<string list>([], classesOfPayments rs)
    let f = flowOfTakesOrders rs
    Assert.Contains(f.Nodes, fun n -> n.Kind = "callee" && n.Name = "Payments Service")
    let callee = f.Nodes |> List.find (fun n -> n.Name = "Payments Service")
    Assert.Contains(f.Edges, fun e -> e.To = callee.Id && e.Responsibilities = [ "Does something else" ])

[<Fact>]
let ``Collaborators that name no responsibility for the capability are not in its flow`` () =
    let meta : Descriptor =
        AppDecl { Name = "Shop Web"; Description = ""; System = "Shop"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Api
                  Lifecycle = ""; Tier = ""; Tags = [] }
    let shop =
        App.ofDescriptors
            [ meta
              resp "Takes orders" "OrderService" "web/s.cs"
              crossDescriptor "No List" "NoList" Direction.Upstream "a" "OrderService" "web/s.cs"
              linked [ "Refunds payment" ] "Other Capability" "OtherCap" Direction.Upstream "b" "OrderService" "web/s.cs"
              linked [ " TAKES orders " ] "Named Caller" "NamedCaller" Direction.Upstream "c" "OrderService" "web/s.cs"
              crossDescriptor "Silent Callee" "Silent" Direction.Downstream "d" "OrderService" "web/s.cs"
              linked [ "Takes orders" ] "Named Callee" "NamedCallee" Direction.Downstream "e" "OrderService" "web/s.cs" ]
        |> App.withComponents [ classOf "OrderService" "web/s.cs" [] ]
    let f = flowOfTakesOrders (Site.routes (indexOf [ shop ]))
    Assert.Equal<string list>([ "NamedCallee"; "NamedCaller" ], f.Nodes |> List.filter (fun n -> n.Kind = "caller" || n.Kind = "callee") |> List.map (_.Name) |> List.sort)

[<Fact>]
let ``A capability page lists the classes that are important for it`` () =
    let important : Descriptor =
        Important { Description = "Core of ordering"; ComponentName = "OrderService"; ComponentSource = "web/s.cs"; Tags = []; App = ""; Responsibilities = [ "Takes orders" ] }
    let shop =
        App.ofDescriptors
            [ AppDecl { Name = "Shop Web"; Description = ""; System = "Shop"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Api; Lifecycle = ""; Tier = ""; Tags = [] }
              resp "Takes orders" "OrderService" "web/s.cs"
              important ]
    let rs = Site.routes (indexOf [ shop ])
    let h = html rs "capabilities/takes-orders/index.html"
    Assert.Contains("<h2>Noteworthy</h2>", h)
    Assert.Contains("OrderService", h.Substring(h.IndexOf "<h2>Noteworthy</h2>"))
    Assert.Contains("\"noteworthy\": [", Site.render explorer Site.Json (page rs "capabilities/takes-orders/index.html"))

[<Fact>]
let ``A flow does not loop when apps call each other`` () =
    // Shipping Service calls Shop Web back, which calls Shipping Service: the walk stops at an app it has been in
    let rs = crossAppsWith true
    let f = flowOfTakesOrders rs
    Assert.Equal(1, (f.Nodes |> List.filter (fun n -> n.Name = "Courier")).Length)
    Assert.Contains(f.Nodes, fun n -> n.Kind = "callee" && n.Name = "Shop Web")

[<Fact>]
let ``A capability that nothing calls and that calls nothing says so`` () =
    let h = html exampleRoutes.Value "capabilities/records-each-payment-for-the-receipt/index.html"
    Assert.Contains("No incoming or outgoing calls are declared", h)
    Assert.DoesNotContain("<svg", h)

[<Fact>]
let ``The capability json has the flow's nodes and edges`` () =
    let json = Site.render explorer Site.Json orderFlow.Value
    Assert.Contains("\"kind\": \"capability\"", json)
    Assert.Contains("\"callGraph\": true", json)
    Assert.Contains("\"kind\": \"carrier\"", json)
    Assert.Contains("\"label\": \"via CardGateway\"", json)

[<Fact>]
let ``No responsibilities gives an empty but valid capabilities page`` () =
    let rs = Site.routes (indexOf [ appOf "Orders" "Shop" "" "" ])
    let h = html rs "capabilities/index.html"
    Assert.Contains("<h1>Capabilities</h1>", h)
    Assert.DoesNotContain("<table", h)
    let json = Site.render explorer Site.Json (page rs "capabilities/index.html")
    Assert.Contains("\"capabilities\": []", json)
    Assert.Contains("\"capabilities\": 0", Site.render explorer Site.Json (page rs "index.html"))

// ---------------------------------------------------------------- negotiate

let private negotiate path accept = Site.negotiate shop.Value path accept

let private formatOf r =
    match r with
    | Site.Found (_, f) -> Some f
    | _ -> None

[<Fact>]
let ``Accept chooses the format`` () =
    Assert.Equal(Some Site.Json, formatOf (negotiate "/owners/orders-team/" "application/json"))
    Assert.Equal(Some Site.Html, formatOf (negotiate "/owners/orders-team/" "text/html"))
    Assert.Equal(Some Site.Html, formatOf (negotiate "/owners/orders-team/" "*/*"))
    Assert.Equal(Some Site.Html, formatOf (negotiate "/owners/orders-team/" ""))
    Assert.Equal(Some Site.Html, formatOf (negotiate "/owners/orders-team/" null))
    Assert.Equal(Some Site.Html, formatOf (negotiate "/" "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8"))
    Assert.Equal(Some Site.Json, formatOf (negotiate "/" "text/html;q=0.5, application/json"))

[<Fact>]
let ``Paths are normalised`` () =
    let same a b = Assert.Equal(negotiate a "", negotiate b "")
    same "/owners/orders-team" "owners/orders-team/index.html"
    same "/owners/orders-team/" "/owners/orders-team/index.html"
    same "/" "/index.html"
    same "" "index.html"
    Assert.NotEqual(Site.NotFound, negotiate "/systems/shop/" "")

[<Fact>]
let ``A suffix or query chooses json over Accept`` () =
    Assert.Equal(Some Site.Json, formatOf (negotiate "/owners/orders-team/index.json" "text/html"))
    Assert.Equal(Some Site.Json, formatOf (negotiate "/owners/orders-team.json" "text/html"))
    Assert.Equal(Some Site.Json, formatOf (negotiate "/owners/orders-team/?format=json" "text/html"))
    Assert.Equal(Some Site.Json, formatOf (negotiate "/index.json" ""))

[<Fact>]
let ``Unacceptable and unknown`` () =
    Assert.Equal(Site.NotAcceptable, negotiate "/" "image/png")
    Assert.Equal(Site.NotAcceptable, negotiate "/" "text/html;q=0")
    Assert.Equal(Site.NotFound, negotiate "/nope/" "text/html")
    Assert.Equal(Site.NotFound, negotiate "/owners/nobody/index.json" "")

[<Fact>]
let ``Capability rows have deterministic unique ids, a suffix for texts that slug alike`` () =
    let app = App.ofDescriptors [ appMeta "A"; resp "A b" "X" ""; resp "A-b" "X" ""; resp "!!!" "X" ""; resp "???" "X" "" ] |> App.withComponents []
    let rs = Site.routes (indexOf [ app ])
    let h = html rs "capabilities/index.html"
    Assert.Contains("<tr id=\"a-b\">", h)
    Assert.Contains("<tr id=\"a-b-2\">", h)
    Assert.Contains("<tr id=\"capability\">", h)
    Assert.Contains("<tr id=\"capability-2\">", h)
    Assert.Equal<string>(h, html (Site.routes (indexOf [ app ])) "capabilities/index.html")
    let json = Site.render explorer Site.Json (page rs "capabilities/index.html")
    Assert.Contains("\"id\": \"a-b-2\"", json)
    // the other tables' rows have no id
    Assert.DoesNotContain("<tr id=", html capRoutes.Value "systems/index.html")

[<Fact>]
let ``Capability rows in the page match the ids of the search urls`` () =
    let h = capHtml.Value
    Assert.Contains("<tr id=\"charges-cards\">", h)
    Assert.Contains("<tr id=\"takes-orders\">", h)

[<Fact>]
let ``The css highlights the targeted row and the script reveals it`` () =
    Assert.Contains("tr:target", SiteTheme.css)
    Assert.Contains("hashchange", SiteTheme.js)

[<Fact>]
let ``The overview links the catalogs when there are apps, and the catalog files are the backstage and datadog output`` () =
    let apps = [ appOf "Orders" "Shop" "Team" "" ]
    let overviewHtml (rs: Route list) = html rs "index.html"
    Assert.Contains("href=\"catalog/backstage.yaml\" download", overviewHtml (Site.routes (indexOf apps)))
    Assert.Contains("href=\"catalog/datadog.yaml\" download", overviewHtml (Site.routes (indexOf apps)))
    Assert.Contains("href=\"catalog/model.c4\" download", overviewHtml (Site.routes (indexOf apps)))
    Assert.DoesNotContain("catalog/", overviewHtml (Site.routes (indexOf [])))
    let bcmd: BackstageCommand = { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" }
    let dcmd: DatadogCommand = { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" }
    let files = Site.catalogFiles apps |> Map.ofList
    Assert.Equal(Backstage.generateCatalog bcmd apps, files["catalog/backstage.yaml"])
    Assert.Equal(Datadog.generateCatalog dcmd apps, files["catalog/datadog.yaml"])
    Assert.Empty(Site.catalogFiles [])

// ---------------------------------------------------------------- code metrics (ADR038)

let private metricRoutes = lazy (Site.routes (MetricsFixture.build ()))
let private unplacedRoutes = lazy (Site.routes (MetricsFixture.buildUnplaced ()))

let private metricHeaders = "<th>Cognitive/100</th><th>Worst method</th><th>Annotated</th>"

[<Fact>]
let ``The apps table of a measured system has the metric columns with a sort key`` () =
    let h = html metricRoutes.Value "systems/shop/index.html"
    Assert.Contains("<th>Repository</th>" + metricHeaders, h)
    // Alpha: cognitive 20 over 200 lines of code is 10.0 per 100, worst method 3, half of the lines annotated
    Assert.Contains("<span class=\"m\" data-sort=\"1000\">10.0</span>", h)
    Assert.Contains("<span class=\"m\" data-sort=\"300\">3</span>", h)
    Assert.Contains("<span class=\"m\" data-sort=\"5000\">50%</span>", h)
    // Delta was not measured: a dash and no sort key
    Assert.Contains("<span class=\"m\" data-sort=\"\">-</span>", h)

[<Fact>]
let ``The owner page and the systems list have the columns when something listed was measured`` () =
    Assert.Contains(metricHeaders, html metricRoutes.Value "owners/team-x/index.html")
    let h = html metricRoutes.Value "systems/index.html"
    Assert.Contains("<th>Owners</th>" + metricHeaders, h)
    // Legacy has nothing measured
    Assert.Contains("<span class=\"m\" data-sort=\"\">-</span>", h)

[<Fact>]
let ``Without metrics the tables and their header are as before`` () =
    let all = shop.Value |> List.map (fun r -> Site.render explorer Site.Html r.Page) |> String.concat "\n"
    Assert.DoesNotContain("Cognitive/100", all)
    Assert.DoesNotContain("data-sort=\"", all.Replace("data-sort=\"\"", ""))
    Assert.DoesNotContain("class=\"m\"", all)
    Assert.DoesNotContain("Unplaced", all)
    Assert.Contains("<th>Lifecycle</th><th>Repository</th></tr>", html shop.Value "owners/orders-team/index.html")

[<Fact>]
let ``The overview summarises the code and the unplaced code, the systems list states the unplaced code`` () =
    let sentence = "Unplaced: 1 type, 8 lines of code, in shared projects that no app reaches."
    let overview = html unplacedRoutes.Value "index.html"
    Assert.Contains("<h2>Code</h2>", overview)
    Assert.Contains("<dt>Lines of code</dt>", overview)
    Assert.Contains(sentence, overview)
    Assert.Contains(sentence, html unplacedRoutes.Value "systems/index.html")
    // measured but nothing unplaced
    let measured = html metricRoutes.Value "index.html"
    Assert.Contains("<h2>Code</h2>", measured)
    Assert.DoesNotContain("Unplaced", measured)
    Assert.DoesNotContain("Unplaced", html metricRoutes.Value "systems/index.html")
    // not measured at all
    let plain = html shop.Value "index.html"
    Assert.DoesNotContain("<h2>Code</h2>", plain)
    Assert.DoesNotContain("Unplaced", plain)

[<Fact>]
let ``The overview counts the unplaced code once and the systems' code as they report it`` () =
    match page unplacedRoutes.Value "index.html" with
    | Overview c ->
        Assert.Equal(1, c.Unplaced.Value.Types)
        Assert.Equal(8, c.Unplaced.Value.Total.Lloc)
        Assert.True(c.Code.Value.Types >= 5)
    | _ -> failwith "not the overview"
    match page shop.Value "index.html" with
    | Overview c ->
        Assert.True(c.Code.IsNone)
        Assert.True(c.Unplaced.IsNone)
    | _ -> failwith "not the overview"

[<Fact>]
let ``The json has metrics on measured apps and systems and the unplaced code, and nothing otherwise`` () =
    let json (rs: Route list) path = Site.render explorer Site.Json (page rs path)
    let system = json metricRoutes.Value "systems/shop/index.html"
    Assert.Contains("\"metrics\"", system)
    let list = json metricRoutes.Value "systems/index.html"
    Assert.Contains("\"metrics\"", list)
    Assert.DoesNotContain("\"unplaced\"", list)
    Assert.Contains("\"metrics\"", json metricRoutes.Value "owners/team-x/index.html")
    let overview = json unplacedRoutes.Value "index.html"
    Assert.Contains("\"metrics\"", overview)
    Assert.Contains("\"unplaced\"", overview)
    Assert.Contains("\"unplaced\"", json unplacedRoutes.Value "systems/index.html")
    Assert.Contains("\"version\": \"0.1\"", overview)
    let plain = json shop.Value "index.html" + json shop.Value "systems/index.html" + json shop.Value "owners/orders-team/index.html"
    Assert.DoesNotContain("\"metrics\"", plain)
    Assert.DoesNotContain("\"unplaced\"", plain)

[<Fact>]
let ``The sort script reads data-sort, numbers as numbers and empty ones last`` () =
    Assert.Contains("[data-sort]", SiteTheme.js)
    Assert.Contains("Number(kx) - Number(ky)", SiteTheme.js)
    Assert.Contains("localeCompare", SiteTheme.js)

[<Fact>]
let ``An app page lists its measured classes, worst first, and Code Metrics is its last section`` () =
    let h = html metricRoutes.Value "apps/shop/alpha/index.html"
    Assert.Contains("<th>Class</th><th>Lines of code</th><th>Cyclomatic</th><th>Cognitive</th><th>Worst method</th>", h)
    // A1: 100 lines of code, cc 10, cognitive 20; A2 follows it (cognitive 0); A3 was not measured
    Assert.Contains("<span class=\"m\" data-sort=\"2000\">20</span>", h)
    Assert.Contains("cc 3, cognitive 3", h)
    // each class has a button into the explorer, opened on it with the app's classes shown
    Assert.Contains("class=\"open\" href=\"../../../explorer/index.html#show=shop_alpha&amp;classes=shop_alpha&amp;select=shop_alpha__a1\" title=\"Open in the explorer\">Explorer</a>", h)
    let last = h.LastIndexOf "<h2>"
    let metrics = h.Substring last
    Assert.StartsWith("<h2>Code Metrics</h2>", metrics)
    Assert.Contains("<table", metrics)
    Assert.True(metrics.IndexOf "A1" < metrics.IndexOf "A2")
    Assert.DoesNotContain("A3", metrics)

[<Fact>]
let ``The app document has the classes with their metrics, an unmeasured app has none`` () =
    let json p = Site.render explorer Site.Json (page metricRoutes.Value p)
    let alpha = json "apps/shop/alpha/index.html"
    Assert.Contains("\"classes\"", alpha)
    Assert.Contains("\"name\": \"A1\"", alpha.Replace("\"name\":\"A1\"", "\"name\": \"A1\""))
    Assert.DoesNotContain("\"classes\"", json "apps/legacy/foxtrot/index.html")
    Assert.DoesNotContain("Cyclomatic", html metricRoutes.Value "apps/legacy/foxtrot/index.html")

[<Fact>]
let ``The explorer is at members detail unless the cache holds only what a describe file without members had`` () =
    let full = Index.persist "2026-01-01T00:00:00Z" [ "Shop.sln" ] "lexical" QueryFixture.apps QueryFixture.typeGraphs
    Assert.Equal(Detail.Members, Site.detailOfPersisted full QueryFixture.apps)
    Assert.Equal(None, Site.fallbackNotice full)
    let apps = [ appOf "Alpha" "Shop" "Team X" "" ]
    let bare = Index.persist "2026-01-01T00:00:00Z" [ "alpha.json" ] "lexical" apps []
    Assert.Equal(Detail.Components, Site.detailOfPersisted bare apps)
    Assert.True((Site.fallbackNotice bare).IsSome)
