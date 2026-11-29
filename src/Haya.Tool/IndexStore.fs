namespace Haya.Tool

open Ferret
open Haya.Core
open System
open System.Threading.Tasks

/// The agent query index on disk (`index.json` plus one text doc per entity for Ferret) and the lookups over it.
module IndexStore =
    open Haya.Tool.Inputs

    let defaultDir = ".haya/index"

    /// A loaded index: the model, the raw persisted document and where it lives.
    type Store = { Dir: string; Persisted: Index.Persisted; Index: Index.Index; Built: bool }

    let private indexFile (dir: string) = IO.combine dir "index.json"
    let private docsDir (dir: string) = IO.combine dir "docs"
    let private docsFile (dir: string) = IO.combine dir "docs.json"
    let private ferretDir (dir: string) = IO.combine dir "ferret"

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
            let docs = writeDocs dir index
            if IO.Directory.Exists(ferretDir dir) then IO.Directory.Delete(ferretDir dir, true)
            use ferret = client dir search
            ferret.BuildIndex (ferretMode search) |> ignore
            return Ok ({ Dir = dir; Persisted = persisted; Index = index; Built = true }, docs)
    }

    let private readPersisted (dir: string) : Result<Index.Persisted, string> =
        match Index.decode (IO.File.ReadAllText(indexFile dir)) with
        | Ok p -> Ok p
        | Error e -> Error $"Cannot read {indexFile dir}: {e}. Rebuild with: haya index <inputs...>"

    let load (dir: string) : Result<Store, string> =
        readPersisted dir
        |> Result.bind (fun p ->
            Index.apps p
            |> Result.map (fun apps ->
                let typeGraphs = p.TypeGraphs
                { Dir = dir; Persisted = p; Index = indexOf apps typeGraphs; Built = false }))

    /// Uses the index when there is one (and no refresh was asked for); otherwise builds it from `--input` paths, the
    /// inputs recorded in an earlier index, `index.inputs` from config, or the `*.sln` files in the current directory.
    let loadOrBuild (dir: string) (refresh: bool) (options: AnalysisOptions) (currentDirectory: string) (inputs: string list) (configured: string list) : Task<Result<Store, string>> = task {
        let exists = IO.File.Exists(indexFile dir)
        if exists && not refresh then return load dir
        else
            let recordedIndex = if exists then (match readPersisted dir with Ok p -> Some p | Error _ -> None) else None
            let recorded = recordedIndex |> Option.map (_.Inputs) |> Option.defaultValue []
            let search = recordedIndex |> Option.map (_.Search) |> Option.defaultValue "lexical"
            let slns () = IO.Directory.GetFiles(currentDirectory, "*.sln") |> Array.sort |> List.ofArray
            let paths =
                [ inputs; recorded; configured; slns () ] |> List.tryFind (fun xs -> not xs.IsEmpty)
            match paths with
            | None -> return Error $"No index at {dir}. Run: haya index <solution or describe files...>"
            | Some paths ->
                match! build dir options search currentDirectory paths with
                | Ok (store, _) -> return Ok store
                | Error e -> return Error e
    }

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

    let header (store: Store) = $"haya index · {age store} · {store.Index.Entities.Length} entities"

    /// Ranked search: Ferret over the entity docs (`mode` overrides the mode recorded in the index; `hybrid` needs the
    /// semantic index, which only `haya index --search hybrid` builds) (rank order kept, never a score threshold), then the
    /// filters, then the entities named exactly by the query move to the top (and are added when they ranked outside the window), then skip and take. Returns the page and the
    /// number of matches after filtering. Falls back to a case-insensitive substring match on name and full name when
    /// Ferret finds nothing. With a filter set Ferret is asked for every doc, so filtering runs over the full ranking and
    /// the total is exact; without one only the top `(offset + limit) * 5` ranked docs are considered (and counted).
    /// An empty `query` (needs a filter) lists the filtered entities in browsing order (systems, apps, persons, types).
    let find (store: Store) (query: string) (kind: Index.EntityKind option) (system: string option) (owner: string option) (lifecycle: string option) (mode: string option) (limit: int) (offset: int) : Index.Entity list * int =
        let filtered = kind.IsSome || system.IsSome || owner.IsSome || lifecycle.IsSome
        let matching = Index.filter store.Index kind system owner lifecycle
        let page (hits: Index.Entity list) =
            hits |> List.skip (min offset hits.Length) |> List.truncate limit, hits.Length
        if String.IsNullOrWhiteSpace query then
            page (Index.browseOrder matching)
        else
            let allowed = matching |> List.map (_.Id) |> Set.ofList
            let fileToId =
                let text = IO.File.ReadAllText(docsFile store.Dir)
                Text.Json.JsonSerializer.Deserialize<Collections.Generic.Dictionary<string, string>>(text)
            let mode = mode |> Option.defaultValue store.Persisted.Search
            use ferret = client store.Dir mode
            let want = if filtered then max 1 store.Index.Entities.Length else (offset + limit) * 5
            let result = ferret.Search(query, want, ferretMode mode)
            let ranked =
                result.Docs
                |> Seq.choose (fun d ->
                    match fileToId.TryGetValue(IO.Path.GetFileName d.File) with
                    | true, id -> Some id
                    | _ -> None)
                |> List.ofSeq
            let ids =
                if ranked.IsEmpty then
                    let q = query.Trim().ToLowerInvariant()
                    store.Index.Entities
                    |> List.filter (fun e -> e.Name.ToLowerInvariant().Contains q || e.FullName.ToLowerInvariant().Contains q)
                    |> List.map (_.Id)
                else ranked
            ids
            |> List.filter allowed.Contains
            |> List.map (fun id -> store.Index.ById[id])
            |> fun hits ->
                // an entity named exactly by the query is a hit even when it ranks outside the Ferret window
                let seen = hits |> List.map (_.Id) |> Set.ofList
                hits @ (matching |> List.filter (fun e -> not (seen.Contains e.Id) && Index.namedBy query e))
            |> Index.exactFirst query
            |> page
