namespace Haya.Tool

open Flap
open Haya.Cli
open Haya.Core
open System
open System.Threading.Tasks

/// The explore verbs (`<noun> ls | show | uses | used-by | impact`, `find`): parse the flags into a `QueryAnswer.Request`,
/// load the index and let `QueryAnswer.answer` (Haya.Core, pure) answer.
///
/// Exit codes: 0 answered (including `find` with no results); 1 usage error, unreadable input, internal error;
/// 2 a name did not resolve or was ambiguous (`show`, `uses`, `used-by`, `impact`). With the json format the resolution
/// object goes to stdout and the exit code is still 2; in text and compact the message goes to stderr.
/// Stdout carries only the answer; every note (building, staleness, warnings) goes to stderr.
module QueryCommand =

    /// An explore command as the CLI runs it: what to answer (`Ask`) and where the index comes from.
    type Request =
        { Ask: QueryAnswer.Request
          CacheDir: string option
          Inputs: string list
          Refresh: bool }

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
          Repos = Matches.getMany Ids.FilterRepo m
          Lifecycles = Matches.getMany Ids.FilterLifecycle m
          Tiers = Matches.getMany Ids.FilterTier m
          Kinds = Matches.getMany Ids.FilterKind m
          Techs = Matches.getMany Ids.FilterTech m
          Apps = Matches.getMany Ids.FilterApp m
          Tags = Matches.getMany Ids.FilterTag m
          Unused = Matches.flag Ids.Unused m
          NoUses = Matches.flag Ids.NoUses m
          Edges = Matches.flag Ids.ListEdges m }

    /// `--sort` with `--asc` or `--desc`: the key and the direction (None: the key's default). The direction without a key, and both
    /// directions, are refused.
    let private sortOf (m: Matches) : Result<Query.SortKey option * bool option, string> =
        let asc, desc = Matches.flag Ids.SortAsc m, Matches.flag Ids.SortDesc m
        if asc && desc then Error "--asc and --desc cannot be used together."
        else
            let direction = if desc then Some true elif asc then Some false else None
            match Matches.tryString Ids.Sort m with
            | Some key -> Query.SortKey.parse key |> Result.map (fun k -> Some k, direction)
            | None -> if direction.IsSome then Error "--asc and --desc need --sort." else Ok (None, None)

    /// Maps the matches of `<noun> <verb>` (or `find`, with `noun` None and verb "find") to a request.
    let mapRequest (noun: Resolve.Noun option) (verb: string) (m: Matches) : Result<Request, string> =
        let name () = Matches.tryString Ids.Name m |> Option.defaultValue ""
        let verbOf () : Result<QueryAnswer.Verb, string> =
            match verb with
            | "ls" ->
                result {
                    let! limit = count Ids.Limit m
                    let! offset = count Ids.Offset m
                    let! sort, descending = sortOf m
                    return QueryAnswer.Ls (Matches.getMany Ids.Terms m, filtersOf m, limit, defaultArg offset 0, sort, descending)
                }
            | "find" ->
                result {
                    let! sort, descending = sortOf m
                    return QueryAnswer.Find (Matches.getMany Ids.Terms m, filtersOf m, sort, descending)
                }
            | "show" -> Ok (QueryAnswer.Show (name (), Matches.flag Ids.Full m))
            | "uses" | "used-by" ->
                result {
                    let! edges = Parse.edges (Matches.getMany Ids.Edges m)
                    let! depth =
                        match Matches.tryString Ids.Depth m with
                        | None -> Ok 1
                        | Some d -> Query.parseDepth d
                    let way = if verb = "uses" then Index.Out else Index.In
                    return QueryAnswer.Relation (way, name (), { Depth = depth; Edges = edges; Expand = Matches.flag Ids.Expand m })
                }
            | "impact" -> Ok (QueryAnswer.Impact (name (), Matches.flag Ids.ThroughEvents m))
            | other -> Error $"Unknown verb '{other}'"
        result {
            let! v = verbOf ()
            return { Ask =
                       { Noun = noun; Verb = v
                         Format = Matches.tryString Ids.OutFormat m
                         Json = Matches.flag Ids.Json m
                         Ids = Matches.flag Ids.ShowIds m }
                     CacheDir = Matches.tryString Ids.CacheDir m
                     Inputs = Matches.getMany Ids.InputFlag m
                     Refresh = Matches.flag Ids.Refresh m }
        }

    // ------------------------------------------------------------------------------------------ running

    let private failure (message: string) : QueryAnswer.Answer = { Code = 1; Out = ""; Err = "Error: " + message }

    /// Loads (or first builds) the index, answers `req` and reports what to print. `say` takes the stderr notes (building,
    /// staleness). `redirected` is whether stdout is redirected (selects compact for `--format auto`).
    let executeWith (start: Busy.Start) (say: string -> unit) (redirected: bool) (currentDirectory: string) (req: Request) : Task<QueryAnswer.Answer> = task {
        match Cli.configOf currentDirectory with
        | Error e -> return failure e
        | Ok cfg ->
            let dir =
                req.CacheDir |> Option.orElse (Config.text cfg "cache.path") |> Option.defaultValue IndexStore.defaultDir
            let includeRefs, globs = Cli.referenceSettings cfg false []
            let options = Inputs.analysisOptions includeRefs globs false |> Inputs.withRepository (Config.repository cfg)
            match! IndexStore.loadOrBuildWith start dir req.Refresh options currentDirectory req.Inputs (Config.list cfg "cache.inputs") with
            | Error e -> return failure e
            | Ok store ->
                // a note, never a rebuild: only the first build and --refresh build
                if not store.Built then IndexStore.staleNote store |> Option.iter say
                IndexStore.emptyNote (IndexStore.age store) store |> Option.iter say
                let format = QueryAnswer.formatOf req.Ask.Format req.Ask.Json redirected
                let header = QueryText.Compact.header (IndexStore.age store) store.Index.Entities.Length
                return QueryAnswer.answer store.Index header (IndexStore.ranking store) format req.Ask
    }

    /// `executeWith` with the build reported as plain lines to `say`, no spinner.
    let execute (say: string -> unit) (redirected: bool) (currentDirectory: string) (req: Request) : Task<QueryAnswer.Answer> =
        executeWith (Busy.saying say) say redirected currentDirectory req
