namespace Haya.Tool

open Ferret
open Haya.Core
open System
open System.Threading.Tasks

/// The agent query index on disk (`index.json` plus one text doc per entity for Ferret) and the lookups over it.
module IndexStore =
    open Haya.Tool.Inputs

    let defaultDir = ".haya/cache"

    /// A loaded index: the model, the raw persisted document and where it lives.
    type Store = { Dir: string; Persisted: Index.Persisted; Index: Index.Index; Built: bool }

    let private indexFile (dir: string) = IO.combine dir "index.json"
    let private docsDir (dir: string) = IO.combine dir "docs"
    let private docsFile (dir: string) = IO.combine dir "docs.json"
    let private ferretDir (dir: string) = IO.combine dir "ferret"

    /// The names shell completion offers, one `<noun><TAB><name>` per line, beside `index.json`: the completer reads only
    /// this file.
    let namesFile (dir: string) = IO.combine dir "names.txt"

    let private writeNames (dir: string) (index: Index.Index) =
        IO.File.WriteAllText(namesFile dir, Query.namesText (Query.names index) + "\n")

    let private typeGraphsOf (loaded: Loaded) : Index.TypeGraph list =
        loaded.TypeGraphs |> List.map (fun (app, nodes, edges) -> { App = app; Nodes = nodes; Edges = edges })

    let private indexOf (apps: Analysis.App list) (typeGraphs: Index.TypeGraph list) =
        Index.ofGraph (Graph.ofApps Detail.Members apps) typeGraphs

    /// A file name for an id: letters, digits, `.`, `-`, `_`; anything else becomes `_`. A clash gets `-n`.
    let private fileNames (ids: string list) : (string * string) list =
        let used = Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
        ids
        |> List.map (fun id ->
            let safe = String(id.ToCharArray() |> Array.map (fun c -> if Char.IsLetterOrDigit c || c = '.' || c = '-' || c = '_' then c else '_'))
            let mutable name = safe
            let mutable n = 2
            while not (used.Add name) do
                name <- $"{safe}-{n}"
                n <- n + 1
            name + ".txt", id)

    let private writeDocs (dir: string) (index: Index.Index) =
        let docs = docsDir dir
        if IO.Directory.Exists docs then IO.Directory.Delete(docs, true)
        IO.Directory.CreateDirectory docs |> ignore
        let names = fileNames (index.Entities |> List.map (_.Id))
        for (file, id) in names do
            IO.File.WriteAllText(IO.combine docs file, Index.document index index.ById[id])
        let map = names |> List.map (fun (f, id) -> $"  {Text.Json.JsonSerializer.Serialize f}: {Text.Json.JsonSerializer.Serialize id}")
        IO.File.WriteAllText(docsFile dir, "{\n" + String.concat ",\n" map + "\n}\n")
        names.Length

    /// The semantic model lives outside the index (and the repo). `FERRET_MODEL_DIR` when set; otherwise a per-user cache
    /// (`<local app data>/haya/ferret`) that Ferret downloads it into on first use (never with `FERRET_OFFLINE=1`).
    /// Lexical search never calls this.
    let private modelDir () : string =
        match Environment.GetEnvironmentVariable "FERRET_MODEL_DIR" with
        | null | "" ->
            let cache = IO.combine (IO.combine (Environment.GetFolderPath Environment.SpecialFolder.LocalApplicationData) "haya") "ferret"
            use c = new FerretClient(FerretOptions(CacheDir = cache))
            c.EnsureModel()
        | d -> d

    let private client (dir: string) (mode: string) =
        let options = FerretOptions(Roots = [| docsDir dir |], CacheDir = ferretDir dir)
        if mode = "hybrid" then options.ModelDir <- modelDir ()
        new FerretClient(options)

    /// `lexical` | `hybrid` (BM25 plus embeddings fused with RRF; downloads a ~32 MB model into Ferret's cache on first use).
    let searchModes = [ "lexical"; "hybrid" ]

    let private ferretMode (mode: string) = if mode = "hybrid" then Hybrid else Lexical

    /// Analyses `paths` (members and type graph), writes the index and its docs, and builds the Ferret index.
    let build (dir: string) (options: AnalysisOptions) (search: string) (currentDirectory: string) (paths: string list) : Task<Result<Store * int, string>> = task {
        let options = { options with Members = true; TypeGraph = true }
        match! loadApps options currentDirectory paths with
        | Error e -> return Error e
        | Ok loaded ->
            let typeGraphs = typeGraphsOf loaded
            let inputs = paths |> List.map (fun p -> IO.Path.GetFullPath(p, currentDirectory))
            let persisted = Index.persist (DateTimeOffset.UtcNow.ToString "o") inputs search loaded.Apps typeGraphs
            let index = indexOf loaded.Apps typeGraphs
            IO.Directory.CreateDirectory dir |> ignore
            IO.File.WriteAllText(indexFile dir, Index.encode persisted)
            writeNames dir index
            let docs = writeDocs dir index
            if IO.Directory.Exists(ferretDir dir) then IO.Directory.Delete(ferretDir dir, true)
            use ferret = client dir search
            ferret.BuildIndex (ferretMode search) |> ignore
            return Ok ({ Dir = dir; Persisted = persisted; Index = index; Built = true }, docs)
    }

    /// What `cache clear` did.
    type ClearResult =
        | Cleared
        | NothingToClear
        | Refused of string

    /// Deletes the cache directory. Refuses unless it holds an `index.json`, so a wrong `--cache` never wipes another folder.
    let clear (dir: string) : ClearResult =
        if not (IO.Directory.Exists dir) then NothingToClear
        elif not (IO.File.Exists(indexFile dir)) then
            Refused $"Refusing to clear {dir}: it has no index.json, so it does not look like a haya cache. Nothing was deleted."
        else
            try
                IO.Directory.Delete(dir, true)
                Cleared
            with e -> Refused $"Could not clear {dir}: {e.Message}"

    let private readPersisted (dir: string) : Result<Index.Persisted, string> =
        match Index.decode (IO.File.ReadAllText(indexFile dir)) with
        | Ok p -> Ok p
        | Error e -> Error $"Cannot read {indexFile dir}: {e}. Rebuild with: haya cache build <inputs...>"

    let load (dir: string) : Result<Store, string> =
        readPersisted dir
        |> Result.bind (fun p ->
            Index.apps p
            |> Result.map (fun apps ->
                let typeGraphs = p.TypeGraphs
                { Dir = dir; Persisted = p; Index = indexOf apps typeGraphs; Built = false }))

    /// The inputs a build uses: `--input` paths, else (on a refresh) the ones the index records, else `cache.inputs` from
    /// config, else the single `*.sln` in `currentDirectory`. Several solutions or none is an error.
    let chooseInputs (explicit: string list) (recorded: string list) (configured: string list) (slns: string list) : Result<string list, string> =
        match [ explicit; recorded; configured ] |> List.tryFind (fun xs -> not xs.IsEmpty) with
        | Some xs -> Ok xs
        | None ->
            match slns with
            | [ sln ] -> Ok [ sln ]
            | [] -> Error "No cache and nothing to build one from. Run: haya cache build <solution or describe files...>"
            | many ->
                let names = many |> List.map IO.Path.GetFileName |> String.concat ", "
                Error $"No cache, and the current directory has several solutions ({names}). Run: haya cache build <solution or describe files...>"

    /// Writes `names.txt` for an index built before it existed, or before it had a noun on each line (quietly: completion
    /// is a convenience).
    let private ensureNames (store: Store) =
        try
            let file = namesFile store.Dir
            let current =
                IO.File.Exists file
                && (IO.File.ReadLines file |> Seq.tryFind (fun l -> l.Trim() <> "") |> Option.forall (fun l -> l.Contains '\t'))
            if not current then writeNames store.Dir store.Index
        with _ -> ()

    /// Uses the index when there is one (and no refresh was asked for); otherwise builds it from `--input` paths, the
    /// inputs recorded in an earlier index (a refresh), `cache.inputs` from config, or the single `*.sln` in the current
    /// directory. `start` makes the `Busy.Sink` that reports the build (spinner or plain lines). A refresh keeps the search mode
    /// of the index it replaces.
    let loadOrBuildWith (start: Busy.Start) (dir: string) (refresh: bool) (options: AnalysisOptions) (currentDirectory: string) (inputs: string list) (configured: string list) : Task<Result<Store, string>> = task {
        let exists = IO.File.Exists(indexFile dir)
        if exists && not refresh then
            return load dir |> Result.map (fun s -> ensureNames s; s)
        else
            let recordedIndex = if exists then (match readPersisted dir with Ok p -> Some p | Error _ -> None) else None
            let recorded = recordedIndex |> Option.map (_.Inputs) |> Option.defaultValue []
            let search = recordedIndex |> Option.map (_.Search) |> Option.defaultValue "lexical"
            let slns = IO.Directory.GetFiles(currentDirectory, "*.sln") |> Array.sort |> List.ofArray
            match chooseInputs inputs recorded configured slns with
            | Error e -> return Error e
            | Ok paths ->
                let labels = paths |> List.map IO.Path.GetFileName
                let sink = start labels
                let options = { options with Phase = sink.Phase; Warn = sink.Warn }
                let watch = Diagnostics.Stopwatch.StartNew()
                let finish (store: Store, _: int) =
                    let line = Status.cachedLine store.Index.Entities.Length (Status.seconds watch.Elapsed.TotalMilliseconds)
                    line, Some line
                let! built = Busy.track sink finish "Building the cache failed" (fun () -> build dir options search currentDirectory paths)
                return built |> Result.map fst
    }

    /// `loadOrBuildWith` with plain progress lines: `say` receives `Building cache for X ...` and `Cached N entities in S s`
    /// (the caller sends them to stderr, or into an answer for the MCP server). No spinner.
    let loadOrBuild (dir: string) (refresh: bool) (options: AnalysisOptions) (currentDirectory: string) (inputs: string list) (configured: string list) (say: string -> unit) : Task<Result<Store, string>> =
        loadOrBuildWith (Busy.saying say) dir refresh options currentDirectory inputs configured

    /// The files whose change makes a cache stale. A solution or project input stands for the source files under its
    /// directory (the annotations live there, and editing them never touches the solution file); any other input (a
    /// `describe` file) stands for itself. `bin`, `obj`, `node_modules`, `.git` and `.haya` are not looked into.
    let private sourceExtensions =
        set [ ".cs"; ".csproj"; ".fs"; ".fsproj"; ".sln"; ".slnx"; ".props"; ".ts"; ".tsx"; ".mts"; ".cts" ]
    let private skippedDirs = set [ "bin"; "obj"; "node_modules"; ".git"; ".haya" ]
    let private projectExtensions = set [ ".sln"; ".slnx"; ".csproj"; ".fsproj" ]

    let private sourceFilesOf (input: string) : (string * string) list =
        if not (IO.File.Exists input) then []
        elif projectExtensions.Contains(IO.Path.GetExtension(input).ToLowerInvariant()) then
            let root = IO.Path.GetDirectoryName input
            let found = Collections.Generic.List<string * string>()
            let pending = Collections.Generic.Stack<string>()
            pending.Push root
            while pending.Count > 0 do
                let dir = pending.Pop()
                try
                    for f in IO.Directory.GetFiles dir do
                        if sourceExtensions.Contains(IO.Path.GetExtension(f).ToLowerInvariant()) then
                            found.Add((f, IO.Path.GetRelativePath(root, f).Replace('\\', '/')))
                    for d in IO.Directory.GetDirectories dir do
                        if not (skippedDirs.Contains(IO.Path.GetFileName d)) then pending.Push d
                with _ -> ()
            List.ofSeq found
        else [ input, IO.Path.GetFileName input ]

    /// The newest source file of the index's inputs and its time, when it is newer than the index itself. None when the index is
    /// current, or an input is gone or has no usable time.
    let newestChange (store: Store) : (string * DateTimeOffset) option =
        match DateTimeOffset.TryParse store.Persisted.CreatedAt with
        | true, built ->
            store.Persisted.Inputs
            |> List.collect sourceFilesOf
            |> List.map (fun (path, shown) -> shown, DateTimeOffset(IO.File.GetLastWriteTimeUtc path))
            |> List.sortByDescending snd
            |> List.tryHead
            |> Option.filter (fun (_, t) -> t > built)
        | _ -> None

    /// The newest source file when it is newer than the index: `cache is older than Example/Shop.cs; --refresh to rebuild`.
    let staleNote (store: Store) : string option =
        newestChange store |> Option.map (fun (shown, _) -> $"cache is older than {shown}; --refresh to rebuild")

    /// A cache with no entities answers every query with nothing, which looks like an answer: say what it means.
    let emptyNote (age: string) (store: Store) : string option =
        if store.Index.Entities.IsEmpty then
            Some $"cache has 0 entities (built {age}): no Haya annotations were found in its inputs. After adding annotations, rebuild with: haya cache build"
        else None

    /// `3m ago`, `2h ago`, `5d ago`.
    let age (store: Store) : string =
        match DateTimeOffset.TryParse store.Persisted.CreatedAt with
        | true, t ->
            let d = DateTimeOffset.UtcNow - t
            if d.TotalSeconds < 60.0 then "just now"
            elif d.TotalMinutes < 60.0 then $"{int d.TotalMinutes}m ago"
            elif d.TotalHours < 48.0 then $"{int d.TotalHours}h ago"
            else $"{int d.TotalDays}d ago"
        | _ -> "unknown age"

    /// The entity ids Ferret ranks for the search terms, best first (the index's own search mode); None when there are no
    /// terms, the docs are missing, Ferret fails or finds nothing, in which case `Query` ranks by its own score.
    let ranking (store: Store) (terms: string list) : string list option =
        let query = String.Join(" ", terms |> List.filter (fun t -> not (String.IsNullOrWhiteSpace t)))
        if query = "" || not (IO.File.Exists(docsFile store.Dir)) then None
        else
            try
                let fileToId =
                    Text.Json.JsonSerializer.Deserialize<Collections.Generic.Dictionary<string, string>>(IO.File.ReadAllText(docsFile store.Dir))
                let mode = store.Persisted.Search
                use ferret = client store.Dir mode
                let result = ferret.Search(query, max 1 store.Index.Entities.Length, ferretMode mode)
                let ids =
                    result.Docs
                    |> Seq.choose (fun d ->
                        match fileToId.TryGetValue(IO.Path.GetFileName d.File) with
                        | true, id -> Some id
                        | _ -> None)
                    |> List.ofSeq
                if ids.IsEmpty then None else Some ids
            with _ -> None
