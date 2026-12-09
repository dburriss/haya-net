module ServeTests

open Haya.Core
open Haya.Core.Analysis
open Xunit

// The request handler of `site serve` (Serve.fs): negotiation, status codes, assets and CORS.

let private explorer = "<html>EXPLORER</html>"

let private appOf name system owner : App =
    let meta : AppDescriptor =
        { Name = name; Description = ""; System = system; Repository = ""; Owner = owner; Tech = ""; Kind = AppKind.Api
          Lifecycle = ""; Tier = ""; Tags = [] }
    App.ofDescriptors [ AppDecl meta ]

let private index = Index.ofGraph (Graph.ofApps Detail.Members [ appOf "Orders" "Shop" "Team" ]) []
let private snapshot = Serve.ofIndex explorer index
let private files = Site.files explorer index |> Map.ofList
let private off : Serve.Options = { Cors = false }
let private on : Serve.Options = { Cors = true }

let private get path accept = Serve.respond off snapshot "GET" path accept
let private header (name: string) (r: Serve.Response) = r.Headers |> List.tryFind (fun (n, _) -> n = name) |> Option.map snd
let private hasCors (r: Serve.Response) = r.Headers |> List.exists (fun (n, _) -> n.StartsWith "Access-Control-")

[<Fact>]
let ``The same URL is html or json by Accept, with Vary`` () =
    let h = get "/" "text/html"
    Assert.Equal(200, h.Status)
    Assert.Equal(Some "text/html; charset=utf-8", header "Content-Type" h)
    Assert.Equal(Some "Accept", header "Vary" h)
    Assert.Equal(files["index.html"], h.Body)
    let j = get "/" "application/json"
    Assert.Equal(Some "application/json; charset=utf-8", header "Content-Type" j)
    Assert.Equal(Some "Accept", header "Vary" j)
    Assert.Equal(files["index.json"], j.Body)

[<Fact>]
let ``Suffix, query, index.html and trailing slash all resolve`` () =
    Assert.Equal(files["owners/index.json"], (get "/owners.json" "").Body)
    Assert.Equal(files["owners/index.json"], (get "/owners/?format=json" "text/html").Body)
    Assert.Equal(files["owners/index.html"], (get "/owners/index.html" "").Body)
    Assert.Equal(files["owners/index.html"], (get "/owners/" "").Body)
    Assert.Equal(files["owners/index.html"], (get "/owners" "*/*").Body)

[<Fact>]
let ``Unknown pages are 404 and unacceptable types 406, both with Vary`` () =
    let n = get "/nope" ""
    Assert.Equal(404, n.Status)
    Assert.Equal(Some "text/plain; charset=utf-8", header "Content-Type" n)
    Assert.Equal(Some "Accept", header "Vary" n)
    let a = get "/" "image/png"
    Assert.Equal(406, a.Status)
    Assert.Equal(Some "Accept", header "Vary" a)
    Assert.Contains("application/json", a.Body)

[<Theory>]
[<InlineData("POST")>]
[<InlineData("PUT")>]
[<InlineData("DELETE")>]
[<InlineData("OPTIONS")>]
let ``Other methods are 405 with Allow`` (m: string) =
    let r = Serve.respond off snapshot m "/" ""
    Assert.Equal(405, r.Status)
    Assert.Equal(Some "GET, HEAD", header "Allow" r)
    Assert.False(hasCors r)

[<Fact>]
let ``HEAD has GET's status and headers and no body; method is case-insensitive`` () =
    let g = get "/" ""
    let h = Serve.respond off snapshot "head" "/" ""
    Assert.Equal(g.Status, h.Status)
    Assert.Equal<(string * string) list>(g.Headers, h.Headers)
    Assert.Equal("", h.Body)
    Assert.Equal(g, Serve.respond off snapshot "get" "/" "")

[<Theory>]
[<InlineData("assets/style.css", "text/css; charset=utf-8")>]
[<InlineData("assets/app.js", "text/javascript; charset=utf-8")>]
[<InlineData("assets/search.json", "application/json; charset=utf-8")>]
[<InlineData("assets/search.js", "text/javascript; charset=utf-8")>]
let ``Assets are served as Site.files writes them, whatever Accept or query`` (path: string, contentType: string) =
    for url, accept in [ "/" + path, ""; "/" + path + "?format=json", "text/html"; path, "image/png" ] do
        let r = get url accept
        Assert.Equal(200, r.Status)
        Assert.Equal(Some contentType, header "Content-Type" r)
        Assert.Equal(files[path], r.Body)

[<Theory>]
[<InlineData("/../etc/passwd")>]
[<InlineData("/assets/../x")>]
[<InlineData("/assets/nope.css")>]
[<InlineData("//")>]
[<InlineData("/%2e%2e/etc/passwd")>]
[<InlineData("/assets/%2e%2e/index.html")>]
[<InlineData("")>]
[<InlineData("?")>]
let ``Odd paths do not throw`` (path: string) =
    let r = get path ""
    Assert.Contains(r.Status, [ 200; 404 ])
    if path.Contains ".." then Assert.Equal(404, r.Status)

[<Fact>]
let ``Without CORS there are no Access-Control headers`` () =
    for path in [ "/"; "/nope"; "/assets/app.js" ] do
        Assert.False(hasCors (get path ""))

[<Fact>]
let ``With CORS every response allows any origin and OPTIONS is a preflight`` () =
    for path, status in [ "/", 200; "/nope", 404; "/assets/app.js", 200 ] do
        let r = Serve.respond on snapshot "GET" path ""
        Assert.Equal(status, r.Status)
        Assert.Equal(Some "*", header "Access-Control-Allow-Origin" r)
    Assert.Equal(Some "*", header "Access-Control-Allow-Origin" (Serve.respond on snapshot "POST" "/" ""))
    let p = Serve.respond on snapshot "OPTIONS" "/" ""
    Assert.Equal(204, p.Status)
    Assert.Equal("", p.Body)
    Assert.Equal(Some "*", header "Access-Control-Allow-Origin" p)
    Assert.Equal(Some "GET, HEAD, OPTIONS", header "Access-Control-Allow-Methods" p)
    Assert.Equal(Some "Accept", header "Access-Control-Allow-Headers" p)
    Assert.Equal(Some "600", header "Access-Control-Max-Age" p)
    Assert.Equal(Some "GET, HEAD, OPTIONS", header "Allow" (Serve.respond on snapshot "POST" "/" ""))
