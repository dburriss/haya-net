// `haya mcp` end to end: the real tool as a child process speaking JSON-RPC over stdio, in a temp directory, against a
// cache built from examples/dotnet/Example.sln. The child's own cache is always passed with --cache, so no .haya folder
// is created in the repository.
[<Xunit.Collection("process-environment")>]
module McpServerTests

open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading.Tasks
open Haya.Core
open Haya.Tool
open Xunit

let private exampleSln = Path.GetFullPath "../../../../../examples/dotnet/Example.sln"

let private tempDir () =
    let dir = Path.Combine(Path.GetTempPath(), "haya-mcp-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory dir |> ignore
    dir

let private cleanup (dir: string) = try Directory.Delete(dir, true) with _ -> ()

/// A cache built once from the example solution, shared (read only) by the tests; each test copies it when it changes it.
let private shared =
    lazy (
        DescriptorTests.useBuildConfiguration ()
        let dir = tempDir ()
        AppDomain.CurrentDomain.ProcessExit.Add(fun _ -> cleanup dir)
        let cache = Path.Combine(dir, "cache")
        let options = Inputs.analysisOptions false [] false
        match IndexStore.loadOrBuild cache true options dir [ exampleSln ] [] ignore |> Async.AwaitTask |> Async.RunSynchronously with
        | Ok store -> store
        | Error e -> failwith e)

let private copyDir (source: string) (target: string) =
    for d in Directory.GetDirectories(source, "*", SearchOption.AllDirectories) do
        Directory.CreateDirectory(d.Replace(source, target)) |> ignore
    Directory.CreateDirectory target |> ignore
    for f in Directory.GetFiles(source, "*", SearchOption.AllDirectories) do
        File.Copy(f, f.Replace(source, target), true)

/// One running `haya mcp`: requests in, one reply line out, every stdout line kept for the purity check.
type private Server(workDir: string, args: string list, env: (string * string) list) =
    let tool = Path.Combine(AppContext.BaseDirectory, "Haya.Tool.dll")
    let psi =
        ProcessStartInfo("dotnet", RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                         WorkingDirectory = workDir)
    do
        DescriptorTests.useBuildConfiguration ()
        psi.ArgumentList.Add tool
        psi.ArgumentList.Add "mcp"
        for a in args do psi.ArgumentList.Add a
        for (k, v) in env do psi.Environment[k] <- v
    let proc = Process.Start psi
    let lines = List<string>()
    let mutable nextId = 0

    member _.StdoutLines = lines
    member _.Stderr = proc.StandardError

    member _.Request(methodName: string, parameters: obj) : JsonElement =
        nextId <- nextId + 1
        let body = JsonSerializer.Serialize({| jsonrpc = "2.0"; id = nextId; ``method`` = methodName; ``params`` = parameters |})
        proc.StandardInput.WriteLine body
        proc.StandardInput.Flush()
        let read = proc.StandardOutput.ReadLineAsync()
        if not (read.Wait(TimeSpan.FromSeconds 120.0)) then failwith "no reply from haya mcp within 120 s"
        lines.Add read.Result
        JsonDocument.Parse(read.Result).RootElement.Clone()

    member _.Notify(methodName: string) =
        proc.StandardInput.WriteLine(JsonSerializer.Serialize({| jsonrpc = "2.0"; ``method`` = methodName |}))
        proc.StandardInput.Flush()

    member this.Initialize() =
        let reply =
            this.Request("initialize", {| protocolVersion = "2025-06-18"; capabilities = obj (); clientInfo = {| name = "test"; version = "1" |} |})
        this.Notify "notifications/initialized"
        reply

    /// The text and isError of a `tools/call`.
    member this.Call(name: string, args: obj) : string * bool =
        let reply = this.Request("tools/call", {| name = name; arguments = args |})
        let result = reply.GetProperty "result"
        let text = result.GetProperty("content").[0].GetProperty("text").GetString()
        text, (result.GetProperty "isError").GetBoolean()

    /// Closes stdin (the client going away) and reads whatever else came out on stdout.
    member _.Close() =
        proc.StandardInput.Close()
        let rest = proc.StandardOutput.ReadToEnd()
        for l in rest.Split('\n', StringSplitOptions.RemoveEmptyEntries) do lines.Add l
        if not (proc.WaitForExit 20000) then proc.Kill()

    interface IDisposable with
        member _.Dispose() = try (if not proc.HasExited then proc.Kill()) with _ -> ()

let private withServer (args: string list) (env: (string * string) list) (f: string -> Server -> unit) =
    let dir = tempDir ()
    use server = new Server(dir, args, env)
    try f dir server finally cleanup dir

let private withCache (f: string -> string -> Server -> unit) =
    let dir = tempDir ()
    let cache = Path.Combine(dir, "cache")
    copyDir shared.Value.Dir cache
    try
        use server = new Server(dir, [ "--cache"; cache ], [])
        f dir cache server
    finally cleanup dir

/// What the CLI's compact format answers for a verb, without the `haya index` header line.
let private cliCompact (noun: Resolve.Noun) (verb: QueryAnswer.Verb) =
    let store = shared.Value
    let req : QueryAnswer.Request = { Noun = Some noun; Verb = verb; Format = Some "compact"; Json = false; Ids = false }
    let a = QueryAnswer.answer store.Index "HEADER" (fun _ -> None) QueryAnswer.Compact req
    a.Out.Split('\n') |> Array.skip 1 |> String.concat "\n"

// ---------------------------------------------------------------- protocol

[<Fact>]
let ``initialize answers quickly and tools/list offers the four tools with schemas`` () =
    withServer [] [] (fun _ server ->
        let watch = Stopwatch.StartNew()
        let init = server.Initialize()
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds 10.0)
        Assert.Equal("haya", init.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString())
        let tools = (server.Request("tools/list", obj ())).GetProperty("result").GetProperty("tools")
        let names = [ for t in tools.EnumerateArray() -> t.GetProperty("name").GetString() ]
        Assert.Equal<string list>([ "find"; "show"; "relations"; "impact" ], names)
        for t in tools.EnumerateArray() do
            Assert.Equal("object", t.GetProperty("inputSchema").GetProperty("type").GetString())
            Assert.False(String.IsNullOrWhiteSpace(t.GetProperty("description").GetString())))

[<Fact>]
let ``one call per tool answers from the cache, nothing but JSON-RPC reaches stdout, and an unresolved name is an error`` () =
    withCache (fun _ _ server ->
        server.Initialize() |> ignore
        let find, findErr = server.Call("find", {| terms = "payments" |})
        Assert.False findErr
        Assert.Contains("PaymentsApi", find)
        let show, showErr = server.Call("show", {| name = "PaymentsApi" |})
        Assert.False showErr
        let rel, relErr = server.Call("relations", {| name = "PaymentsApi"; direction = "uses" |})
        Assert.False relErr
        Assert.False(String.IsNullOrWhiteSpace rel)
        let impact, impactErr = server.Call("impact", {| name = "PaymentsApi" |})
        Assert.False impactErr
        Assert.Contains("Complete:", impact)
        let missing, missingErr = server.Call("show", {| name = "Paymnts" |})
        Assert.True missingErr
        Assert.Contains("PaymentsApi", missing)
        let wrong, wrongErr = server.Call("show", {| nme = "x" |})
        Assert.True wrongErr
        let unknown, unknownErr = server.Call("nope", obj ())
        Assert.True unknownErr
        // a loaded cache says nothing in-band
        Assert.DoesNotContain("Building cache", show)
        server.Close()
        Assert.NotEmpty server.StdoutLines
        for line in server.StdoutLines do
            let doc = JsonDocument.Parse line
            Assert.Equal("2.0", doc.RootElement.GetProperty("jsonrpc").GetString()))

[<Fact>]
let ``show and impact read as the CLI compact output apart from the header and the in-band lines`` () =
    withCache (fun _ _ server ->
        server.Initialize() |> ignore
        let show, _ = server.Call("show", {| name = "PaymentsApi" |})
        Assert.Equal(cliCompact Resolve.Noun.App (QueryAnswer.Show("PaymentsApi", false)), show)
        let impact, _ = server.Call("impact", {| name = "PaymentsApi" |})
        let withoutComplete = impact.Split('\n') |> Array.filter (fun l -> not (l.StartsWith "Complete:")) |> String.concat "\n"
        Assert.Equal(cliCompact Resolve.Noun.App (QueryAnswer.Impact("PaymentsApi", false)), withoutComplete))

// ---------------------------------------------------------------- cache state

[<Fact>]
let ``with no cache and no inputs a call is an error naming the command to run`` () =
    withServer [ "--cache"; "nowhere" ] [] (fun dir server ->
        server.Initialize() |> ignore
        let text, isError = server.Call("find", {| terms = "x" |})
        Assert.True isError
        Assert.Contains("haya cache build", text)
        Assert.False(Directory.Exists(Path.Combine(dir, "nowhere"))))

[<Fact>]
let ``the first call builds the cache from --input and puts the progress lines in the answer`` () =
    withServer [ "--cache"; "idx"; "--input"; exampleSln ] [] (fun dir server ->
        server.Initialize() |> ignore
        let text, isError = server.Call("find", {| terms = "payments" |})
        Assert.False isError
        Assert.StartsWith("Building cache for Example.sln", text)
        Assert.Contains("entities in", text)
        Assert.Contains("PaymentsApi", text)
        let second, _ = server.Call("show", {| name = "PaymentsApi" |})
        Assert.DoesNotContain("Building cache", second)
        Assert.True(File.Exists(Path.Combine(dir, "idx", "index.json"))))

[<Fact>]
let ``a build past the wait answers that the cache is building, finishes in the background and is then used`` () =
    withServer [ "--cache"; "idx"; "--input"; exampleSln ] [ "HAYA_MCP_BUILD_WAIT_SECONDS", "0" ] (fun _ server ->
        server.Initialize() |> ignore
        let first, firstErr = server.Call("find", {| terms = "payments" |})
        Assert.False firstErr
        Assert.Matches(@"^Cache is building \(started \d+ s ago\), retry in ~30 s", first)
        // retry until the background build is done
        let mutable text = first
        let watch = Stopwatch.StartNew()
        while text.StartsWith "Cache is building" && watch.Elapsed < TimeSpan.FromSeconds 90.0 do
            Threading.Thread.Sleep 500
            text <- fst (server.Call("find", {| terms = "payments" |}))
        Assert.Contains("PaymentsApi", text))

[<Fact>]
let ``a stale cache answers and adds one trailing line`` () =
    withCache (fun _ cache server ->
        let file = Path.Combine(cache, "index.json")
        let json = File.ReadAllText file
        let rewritten = System.Text.RegularExpressions.Regex.Replace(json, "\"createdAt\": \"[^\"]*\"", "\"createdAt\": \"2000-01-01T00:00:00.0000000+00:00\"")
        File.WriteAllText(file, rewritten)
        server.Initialize() |> ignore
        let text, isError = server.Call("show", {| name = "PaymentsApi" |})
        Assert.False isError
        Assert.EndsWith("; run haya cache build", text)
        Assert.Matches(@"cache is older than Example(\.Worker)?/", text)
        Assert.Contains("PaymentsApi", text))

[<Fact>]
let ``a cache rebuilt by another process is picked up on the next call`` () =
    withCache (fun _ cache server ->
        server.Initialize() |> ignore
        let before, _ = server.Call("show", {| name = "PaymentsApi" |})
        Assert.DoesNotContain("older than", before)
        // the cache changes underneath: now it is stale (an old createdAt) and the file time moves
        let file = Path.Combine(cache, "index.json")
        let json = File.ReadAllText file
        File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(json, "\"createdAt\": \"[^\"]*\"", "\"createdAt\": \"2000-01-01T00:00:00.0000000+00:00\""))
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes 1.0)
        let after, _ = server.Call("show", {| name = "PaymentsApi" |})
        Assert.Contains("older than Example", after))
