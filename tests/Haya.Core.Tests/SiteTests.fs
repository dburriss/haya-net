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
        return! sln |> Descriptors.getAnalysisWithOptions { Members = members; TypeGraph = false } Roslyn.ReferenceOptions.none "" Descriptors.attributeNames
    } |> Async.AwaitTask |> Async.RunSynchronously

let private exampleRoutes =
    lazy (
        let a = fromSolution "../../../../../examples/dotnet/Example.sln" true
        Site.routes (indexOf [ App.ofDescriptors a.Descriptors |> App.withComponents a.Components ]))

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
let ``The explorer page links back to the site and keeps the viewer's own html`` () =
    let viewer = "<header><a id=\"docs\" href=\"x\">Docs</a></header>"
    let out = Site.render viewer Site.Html (page exampleRoutes.Value "explorer/index.html")
    Assert.Contains("<a href=\"../index.html\">Overview</a><a href=\"../owners/index.html\">Owners</a><a href=\"../systems/index.html\">Systems</a><a id=\"docs\"", out)
    // no docs link to anchor on: untouched
    Assert.Equal("<html>EXPLORER</html>", html exampleRoutes.Value "explorer/index.html")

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
