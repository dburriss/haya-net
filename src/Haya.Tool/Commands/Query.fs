namespace Haya.Tool

open Flap
open Haya.Cli
open Haya.Core
open System
open System.Threading.Tasks

/// The explore verbs (`<noun> ls | show | uses | used-by | impact`, `find`): load the index, resolve the name, run the
/// `Query` function, render and pick the exit code. Everything but `execute` is pure over an index, so it is testable
/// without a console.
///
/// Exit codes: 0 answered (including `find` with no results); 1 usage error, unreadable input, internal error;
/// 2 a name did not resolve or was ambiguous (`show`, `uses`, `used-by`, `impact`). With the json format the resolution
/// object goes to stdout and the exit code is still 2; in text and compact the message goes to stderr.
/// Stdout carries only the answer; every note (building, staleness, warnings) goes to stderr.
module QueryCommand =

    type Format =
        | Text
        | Compact
        | Json

    type Verb =
        | Ls of terms: string list * filters: Query.Filters * limit: int option * offset: int
        | Find of terms: string list * filters: Query.Filters
        | Show of name: string * full: bool
        | Relation of way: Index.Way * name: string * options: Query.RelationOptions
        | Impact of name: string * throughEvents: bool

    /// A parsed explore command. `Noun` is None for `find`.
    type Request =
        { Noun: Resolve.Noun option
          Verb: Verb
          /// `--format` as typed (auto | text | compact | json), None when absent.
          Format: string option
          Json: bool
          Ids: bool
          CacheDir: string option
          Inputs: string list
          Refresh: bool }

    /// What a command came to: the exit code, the answer for stdout and the message for stderr ("" for none).
    type Answer = { Code: int; Out: string; Err: string }

    // ------------------------------------------------------------------------------------------ parsing

    let private count (id: string) (m: Matches) : Result<int option, string> =
        match Matches.tryString id m with
        | None -> Ok None
        | Some s ->
            match Int32.TryParse s with
            | true, n when n >= 0 -> Ok (Some n)
            | _ -> Error $"--{id} needs a whole number of 0 or more, got '{s}'"

    let private filtersOf (m: Matches) : Query.Filters =
        { Systems = Matches.getMany Ids.FilterSystem m
          Owners = Matches.getMany Ids.FilterOwner m
          Lifecycles = Matches.getMany Ids.FilterLifecycle m
          Tiers = Matches.getMany Ids.FilterTier m
          Kinds = Matches.getMany Ids.FilterKind m
          Techs = Matches.getMany Ids.FilterTech m
          Apps = Matches.getMany Ids.FilterApp m }

    /// Maps the matches of `<noun> <verb>` (or `find`, with `noun` None and verb "find") to a request.
    let mapRequest (noun: Resolve.Noun option) (verb: string) (m: Matches) : Result<Request, string> =
        let name () = Matches.tryString Ids.Name m |> Option.defaultValue ""
        let verbOf () : Result<Verb, string> =
            match verb with
            | "ls" ->
                result {
                    let! limit = count Ids.Limit m
                    let! offset = count Ids.Offset m
                    return Ls (Matches.getMany Ids.Terms m, filtersOf m, limit, defaultArg offset 0)
                }
            | "find" -> Ok (Find (Matches.getMany Ids.Terms m, filtersOf m))
            | "show" -> Ok (Show (name (), Matches.flag Ids.Full m))
            | "uses" | "used-by" ->
                result {
                    let! edges = Parse.edges (Matches.getMany Ids.Edges m)
                    let depth = Matches.tryString Ids.Depth m |> Option.map int |> Option.defaultValue 1
                    let way = if verb = "uses" then Index.Out else Index.In
                    return Relation (way, name (), { Depth = depth; Edges = edges; Expand = Matches.flag Ids.Expand m })
                }
            | "impact" -> Ok (Impact (name (), Matches.flag Ids.ThroughEvents m))
            | other -> Error $"Unknown verb '{other}'"
        result {
            let! v = verbOf ()
            return { Noun = noun; Verb = v
                     Format = Matches.tryString Ids.OutFormat m
                     Json = Matches.flag Ids.Json m
                     Ids = Matches.flag Ids.ShowIds m
                     CacheDir = Matches.tryString Ids.CacheDir m
                     Inputs = Matches.getMany Ids.InputFlag m
                     Refresh = Matches.flag Ids.Refresh m }
        }

    // ------------------------------------------------------------------------------------------ formats

    /// `--json` and `--format json` are JSON; `text` and `compact` are as asked; `auto` (the default) is compact when
    /// stdout is redirected (so a pipe or an agent gets the measured format) and text on a terminal.
    let formatOf (choice: string option) (json: bool) (redirected: bool) : Format =
        if json then Json
        else
            match choice |> Option.map (fun s -> s.ToLowerInvariant()) with
            | Some "json" -> Json
            | Some "text" -> Text
            | Some "compact" -> Compact
            | _ -> if redirected then Compact else Text

    // ------------------------------------------------------------------------------------------ answering

    let private ok (format: Format) (header: string) (body: string) : Answer =
        { Code = 0; Out = (if format = Compact then header + "\n" + body else body); Err = "" }

    let private failure (message: string) : Answer = { Code = 1; Out = ""; Err = "Error: " + message }

    /// The answer to `req` over `index`. `header` is the compact format's first line; `rank` ranks entity ids for search
    /// terms (None: `Query` scores them itself).
    let answer (index: Index.Index) (header: string) (rank: string list -> string list option) (format: Format) (req: Request) : Answer =
        let human : QueryText.Human.Options = { Ids = req.Ids }
        let nounOf () = req.Noun |> Option.defaultValue Resolve.Noun.App
        let withName (noun: Resolve.Noun) (name: string) (run: Resolve.Ref -> Answer) : Answer =
            match Resolve.resolve index noun name with
            | Resolve.Found r -> run r
            | resolution ->
                match format, QueryText.Json.resolution noun name resolution with
                | Json, Some json -> { Code = 2; Out = json; Err = "" }
                | _ -> { Code = 2; Out = ""; Err = QueryText.resolutionText noun name resolution }
        let rankOf (terms: string list) = if terms |> List.exists (fun t -> t.Trim() <> "") then rank terms else None
        match req.Verb with
        | Ls (terms, filters, limit, offset) ->
            let options : Query.ListOptions = { Filters = filters; Terms = terms; Ranking = rankOf terms; Limit = limit; Offset = offset }
            match Query.ls index (nounOf ()) options with
            | Error e -> failure e
            | Ok page ->
                ok format header
                    (match format with
                     | Text -> QueryText.Human.ls human page
                     | Compact -> QueryText.Compact.ls page
                     | Json -> QueryText.Json.ls page)
        | Find (terms, filters) ->
            let options = { Query.FindOptions.defaults with Filters = filters; Ranking = rankOf terms }
            match Query.find index terms options with
            | Error e -> failure e
            | Ok found ->
                ok format header
                    (match format with
                     | Text -> QueryText.Human.find human found
                     | Compact -> QueryText.Compact.find found
                     | Json -> QueryText.Json.find found)
        | Show (name, full) ->
            withName (nounOf ()) name (fun r ->
                match Query.show index r with
                | None -> failure $"{r.Name} is not in the index"
                | Some s ->
                    ok format header
                        (match format with
                         | Text -> QueryText.Human.show human s
                         | Compact -> QueryText.Compact.show full s
                         | Json -> QueryText.Json.show s))
        | Relation (way, name, options) ->
            withName (nounOf ()) name (fun r ->
                match Query.relation index way r options with
                | None -> failure $"{r.Name} is not in the index"
                | Some rel ->
                    ok format header
                        (match format with
                         | Text -> QueryText.Human.relation human rel
                         | Compact -> QueryText.Compact.relation rel
                         | Json -> QueryText.Json.relation rel))
        | Impact (name, throughEvents) ->
            withName (nounOf ()) name (fun r ->
                match Query.impact index throughEvents r with
                | None -> failure $"Nothing to analyse for {r.Name}: it has no apps in the index"
                | Some i ->
                    ok format header
                        (match format with
                         | Text -> QueryText.Human.impact human i
                         | Compact -> QueryText.Compact.impact i
                         | Json -> QueryText.Json.impact i))

    // ------------------------------------------------------------------------------------------ running

    /// Loads (or first builds) the index, answers `req` and reports what to print. `say` takes the stderr notes (building,
    /// staleness). `redirected` is whether stdout is redirected (selects compact for `--format auto`).
    let execute (say: string -> unit) (redirected: bool) (currentDirectory: string) (req: Request) : Task<Answer> = task {
        match Cli.configOf currentDirectory with
        | Error e -> return failure e
        | Ok cfg ->
            let dir =
                req.CacheDir |> Option.orElse (Config.text cfg "cache.path") |> Option.defaultValue IndexStore.defaultDir
            let includeRefs, globs = Cli.referenceSettings cfg false []
            let options = Inputs.analysisOptions includeRefs globs false
            match! IndexStore.loadOrBuild dir req.Refresh options currentDirectory req.Inputs (Config.list cfg "cache.inputs") say with
            | Error e -> return failure e
            | Ok store ->
                // a note, never a rebuild: only the first build and --refresh build
                if not store.Built then IndexStore.staleNote store |> Option.iter say
                let format = formatOf req.Format req.Json redirected
                let header = QueryText.Compact.header (IndexStore.age store) store.Index.Entities.Length
                return answer store.Index header (IndexStore.ranking store) format req
    }
