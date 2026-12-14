namespace Haya.Tool

open Haya.Core
open System
open System.Net
open System.Text
open System.Threading
open System.Threading.Tasks

/// `haya site generate`: loads (or first builds) the cache as the explore verbs do and writes the static site of it
/// (`Site.filesOfPersisted`, Haya.Core) under the output folder. Notes (building, staleness) and errors go to stderr; stdout
/// carries the one result line. Exit codes: 0 written; 1 usage error, unreadable input, internal error.
module SiteCommand =

    let defaultOutput = "./site"
    let defaultHost = "127.0.0.1"
    let defaultPort = 8080

    /// The config, cache directory and analysis options shared by `generate` and `serve`, then the cache loaded as the explore
    /// verbs do (`loadOrBuild`, notes to stderr). `rebuild` runs `loadOrBuild` again with `refresh = true` (same options).
    let private open' (currentDirectory: string) (cacheDir: string option) (inputs: string list) (refresh: bool)
        : Task<Result<Config.Resolved * IndexStore.Store * (unit -> Task<Result<IndexStore.Store, string>>), string>> = task {
        let say (line: string) = eprintfn "%s" line
        match Cli.configOf currentDirectory with
        | Error e -> return Error e
        | Ok cfg ->
            let dir = cacheDir |> Option.orElse (Config.text cfg "cache.path") |> Option.defaultValue IndexStore.defaultDir
            let includeRefs, globs = Cli.referenceSettings cfg false []
            let options = Inputs.analysisOptions includeRefs globs false |> Inputs.withRepository (Config.repository cfg)
            let configured = Config.list cfg "cache.inputs"
            let load refresh = IndexStore.loadOrBuild dir refresh options currentDirectory inputs configured say
            // only the first build shows the spinner; a rebuild on request (`rebuild`) keeps the plain lines
            let! loaded = IndexStore.loadOrBuildWith Busy.onStderr dir refresh options currentDirectory inputs configured
            match loaded with
            | Error e -> return Error e
            | Ok store ->
                // a note, never a rebuild: only the first build and --refresh build
                if not store.Built then IndexStore.staleNote store |> Option.iter say
                IndexStore.emptyNote (IndexStore.age store) store |> Option.iter say
                return Ok (cfg, store, (fun () -> load true))
    }

    let generate (currentDirectory: string) (output: string option) (cacheDir: string option) (inputs: string list) (refresh: bool) : int =
        let fail (message: string) =
            eprintfn "Error: %s" message
            1
        match open' currentDirectory cacheDir inputs refresh |> Async.AwaitTask |> Async.RunSynchronously with
        | Error e -> fail e
        | Ok (cfg, store, _) ->
            match Site.filesOfPersisted (Config.viewer cfg) store.Persisted store.Index with
            | Error e -> fail e
            | Ok files ->
                Site.fallbackNotice store.Persisted |> Option.iter (eprintfn "Note: %s")
                let folder = output |> Option.defaultWith (fun () -> Config.outputPath cfg "site" defaultOutput)
                for (path, content) in files do
                    IO.write (IO.combine folder path) content |> ignore
                printfn "Wrote %d files to %s" files.Length folder
                0

    /// How often a request may trigger the staleness check (a stat walk over the source tree).
    let private checkIntervalMs = 2000L

    /// A free TCP port: HttpListener cannot bind port 0, so bind a TcpListener to it, read the port and release it.
    let private freePort () =
        let l = new Sockets.TcpListener(IPAddress.Loopback, 0)
        l.Start()
        let port = (l.LocalEndpoint :?> IPEndPoint).Port
        l.Stop()
        port

    /// The URL prefix HttpListener needs. It matches the Host header against the prefix, and a wildcard bind needs `+`
    /// (any host name) instead of an address; IPv6 literals need brackets.
    let private prefixOf (host: string) (port: int) =
        let h =
            match host with
            | "0.0.0.0" | "::" | "[::]" | "*" | "+" -> "+"
            | h when h.Contains ':' && not (h.StartsWith "[") -> $"[{h}]"
            | h -> h
        $"http://{h}:{port}/"

    /// Serves the site until `cancellation` is cancelled; returns the exit code (0 stopped, 1 could not start). `port = 0` picks
    /// a free port. `onListening` receives the URL once the listener is up. Notes and errors go to stderr.
    let serveUntil (currentDirectory: string) (cacheDir: string option) (inputs: string list) (refresh: bool)
                   (host: string) (port: int) (cors: bool) (cancellation: CancellationToken) (onListening: string -> unit) : Task<int> = task {
        let say (line: string) = eprintfn "%s" line
        let fail (message: string) =
            eprintfn "Error: %s" message
            1
        let! opened = open' currentDirectory cacheDir inputs refresh
        match opened with
        | Error e -> return fail e
        | Ok (cfg, store0, rebuild) ->
            let viewer = Config.viewer cfg
            match Serve.prepare viewer store0.Persisted store0.Index with
            | Error e -> return fail e
            | Ok snapshot0 ->
                Site.fallbackNotice store0.Persisted |> Option.iter (eprintfn "Note: %s")
                let options: Serve.Options = { Cors = cors }
                let realPort = if port = 0 then freePort () else port
                let listener = new HttpListener()
                listener.Prefixes.Add(prefixOf host realPort)
                let started =
                    try
                        listener.Start()
                        Ok ()
                    with
                    | :? HttpListenerException as e ->
                        Error $"could not listen on {host}:{realPort}: {e.Message} (try --port)"
                    | e -> Error $"could not listen on {host}:{realPort}: {e.Message}"
                match started with
                | Error e ->
                    listener.Close()
                    return fail e
                | Ok () ->
                    // the site being served; swapped whole, so a request reads a store and snapshot that belong together
                    let mutable current = (store0, snapshot0)
                    let gate = obj ()
                    let clock = Diagnostics.Stopwatch.StartNew()
                    let mutable lastCheck = clock.ElapsedMilliseconds
                    let mutable inflight: Task = null
                    // the change a failed rebuild was for: not retried until a newer or different file shows up
                    let mutable failed: (string * DateTimeOffset) option = None

                    let check () =
                        try
                            let (store, _) = current
                            match IndexStore.newestChange store with
                            | None -> ()
                            | Some change when failed = Some change -> ()
                            | Some (shown, _ as change) ->
                                say $"Rebuilding: cache is older than {shown}"
                                let watch = Diagnostics.Stopwatch.StartNew()
                                let rebuilt =
                                    try rebuild().GetAwaiter().GetResult()
                                    with e -> Error e.Message
                                let next =
                                    rebuilt |> Result.bind (fun s ->
                                        Serve.prepare viewer s.Persisted s.Index |> Result.map (fun snap -> s, snap))
                                match next with
                                | Ok pair ->
                                    current <- pair
                                    failed <- None
                                    let seconds = watch.Elapsed.TotalSeconds.ToString("0.#", Globalization.CultureInfo.InvariantCulture)
                                    say $"Rebuilt in {seconds} s"
                                | Error e ->
                                    failed <- Some change
                                    say $"Error: rebuild failed, still serving the previous site: {e}"
                        with e -> say $"Error: staleness check failed: {e.Message}"

                    // At most one check or rebuild runs at a time; a request that finds one running waits for it, and the
                    // 2 s throttle is measured from the end of the last one so a burst cannot start two.
                    let ensureFresh () : Task =
                        lock gate (fun () ->
                            if not (isNull inflight) then inflight
                            elif clock.ElapsedMilliseconds - lastCheck >= checkIntervalMs then
                                inflight <-
                                    Task.Run(fun () ->
                                        try check ()
                                        finally
                                            lock gate (fun () ->
                                                lastCheck <- clock.ElapsedMilliseconds
                                                inflight <- null))
                                inflight
                            else null)

                    let utf8 = new UTF8Encoding(false)
                    let handle (ctx: HttpListenerContext) : Task = task {
                        let res = ctx.Response
                        try
                            try
                                let pending = ensureFresh ()
                                if not (isNull pending) then do! pending
                                let (_, snapshot) = current
                                let req = ctx.Request
                                let accept = match req.Headers["Accept"] with null -> "" | a -> a
                                let r = Serve.respond options snapshot req.HttpMethod req.RawUrl accept
                                let isHead = req.HttpMethod.ToUpperInvariant() = "HEAD"
                                // Core leaves Content-Length to us; for HEAD it is the length of the GET body
                                let bodyBytes =
                                    if isHead then utf8.GetBytes((Serve.respond options snapshot "GET" req.RawUrl accept).Body)
                                    else utf8.GetBytes r.Body
                                res.StatusCode <- r.Status
                                for (k, v) in r.Headers do
                                    if k = "Content-Type" then res.ContentType <- v else res.Headers.Set(k, v)
                                res.ContentLength64 <- int64 bodyBytes.Length
                                if not isHead && bodyBytes.Length > 0 then
                                    do! res.OutputStream.WriteAsync(bodyBytes, 0, bodyBytes.Length)
                            with
                            | :? ObjectDisposedException -> () // HttpListener already answered itself (e.g. 411 Length Required)
                            | e ->
                                say $"Error: request failed: {e}"
                                try
                                    let b = utf8.GetBytes "Internal server error\n"
                                    res.StatusCode <- 500
                                    res.ContentType <- "text/plain; charset=utf-8"
                                    res.ContentLength64 <- int64 b.Length
                                    do! res.OutputStream.WriteAsync(b, 0, b.Length)
                                with _ -> ()
                        finally
                            try res.Close() with _ -> ()
                    }

                    use _stop = cancellation.Register(fun () -> try listener.Close() with _ -> ())
                    onListening $"http://{host}:{realPort}/"
                    let mutable running = true
                    while running do
                        try
                            let! ctx = listener.GetContextAsync()
                            Task.Run(fun () -> handle ctx) |> ignore
                        with
                        | _ when cancellation.IsCancellationRequested || not listener.IsListening -> running <- false
                        | e -> say $"Error: accept failed: {e.Message}"
                    return 0
    }

    /// `haya site serve`: `serveUntil` with Ctrl-C wired to a clean stop. The URL goes to stdout once listening.
    let serve (currentDirectory: string) (cacheDir: string option) (inputs: string list) (refresh: bool) (host: string) (port: int) (cors: bool) : int =
        use cts = new CancellationTokenSource()
        let onCancel = ConsoleCancelEventHandler(fun _ args ->
            args.Cancel <- true
            try cts.Cancel() with _ -> ())
        Console.CancelKeyPress.AddHandler onCancel
        try
            serveUntil currentDirectory cacheDir inputs refresh host port cors cts.Token
                (fun url -> printfn "Serving site at %s (Ctrl-C to stop)" url)
            |> Async.AwaitTask |> Async.RunSynchronously
        finally
            Console.CancelKeyPress.RemoveHandler onCancel
