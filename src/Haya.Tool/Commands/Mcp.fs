namespace Haya.Tool

open Haya.Core
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting
open Microsoft.Extensions.Logging
open ModelContextProtocol.Protocol
open ModelContextProtocol.Server
open System
open System.Collections.Concurrent
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks

/// `haya mcp`: the four `McpTools` over stdio for coding agents (Model Context Protocol, JSON-RPC on stdin/stdout).
///
/// Starts instantly and loads the cache on the first call (building it when there is none and one input can be found).
/// Every call checks `index.json`'s time and reloads when another process rebuilt it. Agents never see stderr, so the
/// progress lines and the staleness note travel inside the answer. stdout carries only JSON-RPC: `Console.Out` is
/// pointed at stderr before the transport starts (the SDK writes to the process's real stdout stream), so a stray
/// `printfn` or a Roslyn/MSBuild warning cannot corrupt the protocol.
module McpCommand =

    /// How long a call waits for a first build before answering "still building" and leaving it to finish.
    let defaultBuildWaitSeconds = 45

    /// The cache as one server sees it: the loaded store and when its file changed, or the build in flight.
    type private State(currentDirectory: string, cacheDir: string option, inputs: string list, refresh: bool, waitSeconds: int) =
        let gate = new SemaphoreSlim(1, 1)
        let notes = ConcurrentQueue<string>()
        let mutable store : IndexStore.Store option = None
        let mutable stamp = DateTime.MinValue
        let mutable refreshPending = refresh
        let mutable building : (Task<Result<IndexStore.Store, string>> * DateTime) option = None
        let mutable dir : string option = None

        let say (line: string) = notes.Enqueue line

        let drainNotes () =
            let all = ResizeArray<string>()
            let mutable line = null
            while notes.TryDequeue(&line) do all.Add line
            List.ofSeq all

        let indexFile (d: string) = Path.Combine(d, "index.json")

        let stampOf (d: string) = File.GetLastWriteTimeUtc(indexFile d)

        /// The cache directory and the analysis settings, as the explore verbs choose them.
        let settings () : Result<string * Inputs.AnalysisOptions * string list, string> =
            match Cli.configOf currentDirectory with
            | Error e -> Error e
            | Ok cfg ->
                let d = cacheDir |> Option.orElse (Config.text cfg "cache.path") |> Option.defaultValue IndexStore.defaultDir
                let includeRefs, globs = Cli.referenceSettings cfg false []
                Ok (d, Inputs.analysisOptions includeRefs globs false |> Inputs.withRepository (Config.repository cfg), Config.list cfg "cache.inputs")

        /// What the model reads when a build is running past the wait.
        let buildingText (started: DateTime) =
            let seconds = int (DateTime.UtcNow - started).TotalSeconds
            $"Cache is building (started {seconds} s ago), retry in ~30 s"

        /// The store to answer from, or the text to answer with instead (isError, text).
        let ensure () : Task<Result<IndexStore.Store, bool * string>> = task {
            match building with
            | Some (t, started) when not t.IsCompleted -> return Error (false, buildingText started)
            | Some (t, _) ->
                building <- None
                match t.Result with
                | Ok s ->
                    store <- Some s
                    stamp <- stampOf s.Dir
                    return Ok s
                | Error e -> return Error (true, e)
            | None ->
                match settings () with
                | Error e -> return Error (true, e)
                | Ok (d, options, configured) ->
                    dir <- Some d
                    let exists = File.Exists(indexFile d)
                    match store with
                    | Some s when not refreshPending && exists && stampOf d = stamp -> return Ok s
                    | Some s when not refreshPending && exists ->
                        // rebuilt elsewhere (haya cache build): pick it up; keep the old one if it cannot be read yet
                        match IndexStore.load d with
                        | Ok fresh ->
                            store <- Some fresh
                            stamp <- stampOf d
                            return Ok fresh
                        | Error _ -> return Ok s
                    | _ ->
                        let needsBuild = refreshPending || not exists
                        if not needsBuild then
                            match IndexStore.loadOrBuild d false options currentDirectory inputs configured say |> fun t -> t.Result with
                            | Ok s ->
                                store <- Some s
                                stamp <- stampOf d
                                return Ok s
                            | Error e -> return Error (true, e)
                        else
                            refreshPending <- false
                            let started = DateTime.UtcNow
                            let work = Task.Run<Result<IndexStore.Store, string>>(fun () -> IndexStore.loadOrBuild d true options currentDirectory inputs configured say)
                            building <- Some (work, started)
                            let! finished = Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(float waitSeconds)))
                            if obj.ReferenceEquals(finished, work) then
                                building <- None
                                match work.Result with
                                | Ok s ->
                                    store <- Some s
                                    stamp <- stampOf s.Dir
                                    return Ok s
                                | Error e -> return Error (true, e)
                            else
                                return Error (false, buildingText started)
        }

        /// Answers a call: the tool's text with the pending notes in front and the staleness note behind.
        member _.Call(tool: string, argsJson: string) : Task<McpTools.ToolResult> = task {
            do! gate.WaitAsync()
            try
                try
                    match! ensure () with
                    | Error (isError, text) ->
                        // a build still running keeps its progress lines for the answer that follows it
                        let prefix = if isError then drainNotes () else []
                        return ({ Text = String.concat "\n" (prefix @ [ text ]); IsError = isError } : McpTools.ToolResult)
                    | Ok s ->
                        let answer = McpTools.runWith (IndexStore.ranking s) s.Index tool argsJson
                        let stale =
                            IndexStore.staleNote s
                            |> Option.map (fun n -> n.Replace("; --refresh to rebuild", "; run haya cache build"))
                            |> Option.toList
                            |> (@) (IndexStore.emptyNote (IndexStore.age s) s |> Option.toList)
                        return { answer with Text = String.concat "\n" (drainNotes () @ [ answer.Text ] @ stale) }
                with e ->
                    return ({ Text = $"haya mcp failed: {e.Message}"; IsError = true } : McpTools.ToolResult)
            finally
                gate.Release() |> ignore
        }

    let private textResult (r: McpTools.ToolResult) =
        let result = CallToolResult()
        result.IsError <- r.IsError
        result.Content.Add(TextContentBlock(Text = r.Text))
        result

    /// Serves MCP on stdin/stdout until stdin closes; the exit code.
    let run (currentDirectory: string) (cacheDir: string option) (inputs: string list) (refresh: bool) : int =
        // before anything can write: stdout is the protocol's, everything else goes to stderr
        Console.SetOut Console.Error
        let wait =
            match Environment.GetEnvironmentVariable "HAYA_MCP_BUILD_WAIT_SECONDS" |> Int32.TryParse with
            | true, n when n >= 0 -> n
            | _ -> defaultBuildWaitSeconds
        let state = State(currentDirectory, cacheDir, inputs, refresh, wait)
        let schemas =
            McpTools.tools
            |> List.map (fun t -> t, JsonDocument.Parse(t.InputSchema).RootElement.Clone())
        let builder = Host.CreateApplicationBuilder([||])
        builder.Logging.ClearProviders() |> ignore
        builder.Services
            .AddMcpServer(fun o -> o.ServerInfo <- Implementation(Name = "haya", Version = "0.1.0"))
            .WithStdioServerTransport()
            .WithListToolsHandler(fun _ _ ->
                let r = ListToolsResult()
                for (t, schema) in schemas do
                    r.Tools.Add(Tool(Name = t.Name, Description = t.Description, InputSchema = schema))
                ValueTask<ListToolsResult>(r))
            .WithCallToolHandler(fun ctx _ ->
                let argsJson =
                    match ctx.Params.Arguments with
                    | null -> "{}"
                    | args -> JsonSerializer.Serialize args
                let name = ctx.Params.Name
                ValueTask<CallToolResult>(
                    task {
                        let! r = state.Call(name, argsJson)
                        return textResult r
                    }))
        |> ignore
        builder.Build().Run()
        0
