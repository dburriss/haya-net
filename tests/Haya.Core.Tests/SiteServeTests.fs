// `haya site serve` over real HTTP: `SiteCommand.serveUntil` on a free port (port 0) against a cache built from a describe
// file in a temp directory, answered by HttpClient. The listener is always stopped (cancellation) when a test ends.
[<Xunit.Collection("process-environment")>]
module SiteServeTests

open System
open System.IO
open System.Net.Http
open System.Net.Sockets
open System.Text
open System.Threading
open System.Threading.Tasks
open Haya.Tool
open Xunit

let private describeJson (appName: string) =
    $$"""{ "apps": [ { "collaborators": [], "meta": { "appName": "{{appName}}", "description": "Handles orders", "system": "Ordering", "repository": "org/ordering", "owner": "Ordering Team" },
  "responsibilities": [ { "description": "Place an order", "componentName": "OrderController", "componentSource": "src/orders.ts" } ] } ], "version": "0.1" }"""

type private Served =
    { Url: string
      Dir: string
      Input: string
      Stop: unit -> int }

let private header (r: HttpResponseMessage) (name: string) : string option =
    match r.Headers.TryGetValues name with
    | true, v -> Some (String.Join(", ", v))
    | _ ->
        match r.Content.Headers.TryGetValues name with
        | true, v -> Some (String.Join(", ", v))
        | _ -> None

let private send (client: HttpClient) (m: HttpMethod) (url: string) (accept: string option) (body: string option) = task {
    use req = new HttpRequestMessage(m, url)
    accept |> Option.iter (fun a -> req.Headers.TryAddWithoutValidation("Accept", a) |> ignore)
    body |> Option.iter (fun b -> req.Content <- new StringContent(b))
    let! res = client.SendAsync req
    let! text = res.Content.ReadAsStringAsync()
    return res, text
}

let private get client url accept = send client HttpMethod.Get url accept None

/// Starts the server (cors on or off) on a describe file holding one app; runs `body`; always stops it and removes the temp dir.
let private withServer (cors: bool) (body: Served -> HttpClient -> Task) : Task = task {
    let dir = Path.Combine(Path.GetTempPath(), "haya-serve-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory dir |> ignore
    let input = Path.Combine(dir, "system.json")
    File.WriteAllText(input, describeJson "Api")
    use cts = new CancellationTokenSource()
    let ready = TaskCompletionSource<string>()
    let server: Task<int> =
        SiteCommand.serveUntil dir (Some (Path.Combine(dir, "cache"))) [ input ] false "127.0.0.1" 0 cors cts.Token (fun url -> ready.TrySetResult url |> ignore)
    let stopped = ref None
    let stop () =
        if stopped.Value.IsNone then
            cts.Cancel()
            stopped.Value <- Some (server.WaitAsync(TimeSpan.FromSeconds 10.0).GetAwaiter().GetResult())
        stopped.Value.Value
    try
        let! first = Task.WhenAny(ready.Task, server)
        if not (obj.ReferenceEquals(first, ready.Task)) then failwithf "server did not start (exit %d)" (server.Result: int)
        use client = new HttpClient(new HttpClientHandler(AllowAutoRedirect = false), Timeout = TimeSpan.FromSeconds 30.0)
        do! body { Url = ready.Task.Result.TrimEnd '/'; Dir = dir; Input = input; Stop = stop } client
    finally
        (try cts.Cancel() with _ -> ())
        (try server.Wait(TimeSpan.FromSeconds 10.0) |> ignore with _ -> ())
        try Directory.Delete(dir, true) with _ -> ()
}

/// A request line written to the socket as is, so no client normalises the path. Returns the status code.
let private raw (url: string) (target: string) : int =
    let uri = Uri url
    use tcp = new TcpClient()
    tcp.Connect(uri.Host, uri.Port)
    let stream = tcp.GetStream()
    let bytes = Encoding.ASCII.GetBytes $"GET {target} HTTP/1.1\r\nHost: {uri.Authority}\r\nConnection: close\r\n\r\n"
    stream.Write(bytes, 0, bytes.Length)
    use reader = new StreamReader(stream, Encoding.ASCII)
    let line = reader.ReadLine()
    int (line.Split(' ').[1])

let private waitFor (what: string) (probe: unit -> Task<bool>) : Task = task {
    let deadline = DateTime.UtcNow.AddSeconds 15.0
    let mutable ok = false
    while not ok && DateTime.UtcNow < deadline do
        let! r = probe ()
        if r then ok <- true else do! Task.Delay 300
    if not ok then failwithf "timed out waiting for %s" what
}

let private future () = DateTime.UtcNow.AddSeconds 5.0

[<Fact>]
let ``the same url answers html or json by Accept, extension or format`` () =
    withServer false (fun s client -> task {
        let url = s.Url + "/apps/ordering/api"
        let! html, htmlBody = get client url None
        Assert.Equal(200, int html.StatusCode)
        Assert.Equal(Some "text/html; charset=utf-8", header html "Content-Type")
        Assert.Equal(Some "Accept", header html "Vary")
        Assert.Contains("<html", htmlBody, StringComparison.OrdinalIgnoreCase)
        let! byAccept, jsonBody = get client url (Some "application/json")
        Assert.Equal(Some "application/json; charset=utf-8", header byAccept "Content-Type")
        Assert.Equal(Some "Accept", header byAccept "Vary")
        Assert.Contains("\"Api\"", jsonBody)
        let! byExt, extBody = get client (url + ".json") None
        Assert.Equal(200, int byExt.StatusCode)
        Assert.Equal(jsonBody, extBody)
        let! byFormat, formatBody = get client (url + "?format=json") None
        Assert.Equal(Some "application/json; charset=utf-8", header byFormat "Content-Type")
        Assert.Equal(jsonBody, formatBody)
        // the root page too
        let! rootJson, _ = get client (s.Url + "/") (Some "application/json")
        Assert.Equal(Some "application/json; charset=utf-8", header rootJson "Content-Type")
    })

[<Fact>]
let ``unknown path is 404, unacceptable type is 406, other methods are 405 with Allow`` () =
    withServer false (fun s client -> task {
        let! nope, _ = get client (s.Url + "/nope") None
        Assert.Equal(404, int nope.StatusCode)
        let! notAcceptable, _ = get client (s.Url + "/") (Some "image/png")
        Assert.Equal(406, int notAcceptable.StatusCode)
        let! post, _ = send client HttpMethod.Post (s.Url + "/") None (Some "x=1")
        Assert.Equal(405, int post.StatusCode)
        Assert.Equal(Some "GET, HEAD", header post "Allow")
        let! put, _ = send client HttpMethod.Put (s.Url + "/") None (Some "x=1")
        Assert.Equal(405, int put.StatusCode)
    })

[<Fact>]
let ``HEAD has the GET headers and length but no body`` () =
    withServer false (fun s client -> task {
        let url = s.Url + "/apps/ordering/api"
        let! g, gBody = get client url None
        let! h, hBody = send client HttpMethod.Head url None None
        Assert.Equal(200, int h.StatusCode)
        Assert.Equal("", hBody)
        Assert.Equal(g.Content.Headers.ContentLength, h.Content.Headers.ContentLength)
        Assert.Equal(int64 (Encoding.UTF8.GetByteCount gBody), h.Content.Headers.ContentLength.Value)
        Assert.Equal(header g "Content-Type", header h "Content-Type")
    })

[<Fact>]
let ``the four assets are served with their content types`` () =
    withServer false (fun s client -> task {
        for (path, contentType) in
            [ "style.css", "text/css; charset=utf-8"
              "app.js", "text/javascript; charset=utf-8"
              "search.js", "text/javascript; charset=utf-8"
              "search.json", "application/json; charset=utf-8" ] do
            let! r, body = get client $"{s.Url}/assets/{path}" None
            Assert.Equal(200, int r.StatusCode)
            Assert.Equal(Some contentType, header r "Content-Type")
            Assert.NotEmpty body
        let! missing, _ = get client (s.Url + "/assets/nope.css") None
        Assert.Equal(404, int missing.StatusCode)
    })

[<Fact>]
let ``without --cors there are no CORS headers and OPTIONS is 405`` () =
    withServer false (fun s client -> task {
        let! r, _ = get client (s.Url + "/") None
        Assert.Equal(200, int r.StatusCode)
        Assert.Empty(r.Headers |> Seq.filter (fun h -> h.Key.StartsWith "Access-Control-"))
        let! o, _ = send client HttpMethod.Options (s.Url + "/") None (Some "x")
        Assert.Equal(405, int o.StatusCode)
        Assert.Empty(o.Headers |> Seq.filter (fun h -> h.Key.StartsWith "Access-Control-"))
    })

[<Fact>]
let ``with --cors responses carry the origin header and OPTIONS is a preflight`` () =
    withServer true (fun s client -> task {
        let! r, _ = get client (s.Url + "/") None
        Assert.Equal(Some "*", header r "Access-Control-Allow-Origin")
        let! o, _ = send client HttpMethod.Options (s.Url + "/") None (Some "x")
        Assert.Equal(204, int o.StatusCode)
        Assert.Equal(Some "*", header o "Access-Control-Allow-Origin")
        Assert.Equal(Some "GET, HEAD, OPTIONS", header o "Access-Control-Allow-Methods")
        Assert.Equal(Some "Accept", header o "Access-Control-Allow-Headers")
    })

[<Fact>]
let ``traversal-looking paths find nothing`` () =
    withServer false (fun s client -> task {
        for target in [ "/assets/../x"; "/assets/%2e%2e/style.css"; "/../../etc/passwd"; "/%2e%2e/%2e%2e/etc/passwd"; "/assets/..%2fstyle.css" ] do
            let status = raw s.Url target
            Assert.True((status = 404 || status = 400), $"{target} gave {status}")
        let! r, _ = get client (s.Url + "/assets/%2e%2e/%2e%2e/etc/passwd") None
        Assert.Contains(int r.StatusCode, [ 400; 404 ])
    })

[<Fact>]
let ``an edited source is rebuilt and served, then cancellation stops with 0`` () =
    withServer false (fun s client -> task {
        let! before, _ = get client (s.Url + "/apps/ordering/api") None
        Assert.Equal(200, int before.StatusCode)
        File.WriteAllText(s.Input, describeJson "Gateway")
        File.SetLastWriteTimeUtc(s.Input, future ())
        do! waitFor "the rebuilt site" (fun () -> task {
            let! r, _ = get client (s.Url + "/apps/ordering/gateway") None
            return int r.StatusCode = 200 })
        let! old, _ = get client (s.Url + "/apps/ordering/api") None
        Assert.Equal(404, int old.StatusCode)
        Assert.Equal(0, s.Stop())
    })

[<Fact>]
let ``a failed rebuild keeps the old site and a later fix is picked up`` () =
    withServer false (fun s client -> task {
        File.WriteAllText(s.Input, "{ not json")
        File.SetLastWriteTimeUtc(s.Input, future ())
        // past the 2 s throttle, so a request runs the failing rebuild; the old site still answers, every time
        do! Task.Delay 2500
        for _ in 1 .. 3 do
            let! r, body = get client (s.Url + "/apps/ordering/api") None
            Assert.Equal(200, int r.StatusCode)
            Assert.Contains("Api", body)
            do! Task.Delay 700
        File.WriteAllText(s.Input, describeJson "Recovered")
        File.SetLastWriteTimeUtc(s.Input, DateTime.UtcNow.AddSeconds 10.0)
        do! waitFor "the fixed site" (fun () -> task {
            let! r, _ = get client (s.Url + "/apps/ordering/recovered") None
            return int r.StatusCode = 200 })
    })
