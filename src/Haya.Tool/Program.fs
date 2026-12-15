namespace Haya.Tool

open System
open Flap
open Haya.Cli
open Haya.Tool.Cli

module Program =

    /// What a command came to: its answer, or a usage mistake (a bad value, broken configuration) with the command it concerns.
    type private Outcome =
        | Answer of Result<int * string, int * string>
        | UsageError of command: Command * message: string
        /// An explore verb ran and printed its own answer; the exit code.
        | Printed of int

    let private run (command: Command) (map: Matches -> Result<'cmd, string>) (exec: 'cmd -> System.Threading.Tasks.Task<Result<int * string, int * string>>) (m: Matches) =
        match map m with
        | Ok cmd -> Answer(exec cmd |> Async.AwaitTask |> Async.RunSynchronously)
        | Error msg -> UsageError(command, msg)

    /// Runs an explore verb: the answer to stdout, the notes and errors to stderr.
    let private explore (command: Command) (noun: Haya.Core.Resolve.Noun option) (verb: string) (m: Matches) : Outcome =
        match QueryCommand.mapRequest noun verb m with
        | Error msg -> UsageError(command, msg)
        | Ok req ->
            let say (line: string) = eprintfn "%s" line
            let answer =
                QueryCommand.executeWith Busy.onStderr say Console.IsOutputRedirected Environment.CurrentDirectory req
                |> Async.AwaitTask |> Async.RunSynchronously
            if answer.Out <> "" then printfn "%s" answer.Out
            if answer.Err <> "" then eprintfn "%s" answer.Err
            Printed answer.Code

    let private dispatch (root: Command) (m: Matches) : Outcome =
        match Matches.subcommand m with
        | Some(("system" | "app" | "owner" | "repo" | "type") as noun, sub) ->
            match Matches.subcommand sub with
            | Some(verb, verbMatches) -> explore root (Haya.Core.Resolve.Noun.tryParse noun) verb verbMatches
            | None -> UsageError(root, $"{noun} needs a verb")
        | Some("find", sub) -> explore root None "find" sub
        | Some("crc", sub) -> run Commands.crc mapCrc execCrcAsync sub
        | Some("describe", sub) -> run Commands.describe mapDescribe execDescribeAsync sub
        | Some("diagram", sub) -> run Commands.diagram mapDiagram execDiagramAsync sub
        | Some("backstage", sub) -> run Commands.backstage mapBackstage execBackstageAsync sub
        | Some("datadog", sub) -> run Commands.datadog mapDatadog execDatadogAsync sub
        | Some("likec4", sub) -> run Commands.likec4 mapLikeC4 execLikeC4Async sub
        | Some("site", sub) ->
            match Matches.subcommand sub with
            | Some("generate", g) ->
                Printed(
                    SiteCommand.generate Environment.CurrentDirectory (Matches.tryString Ids.Output g)
                        (Matches.tryString Ids.CacheDir g) (Matches.getMany Ids.InputFlag g) (Matches.flag Ids.Refresh g))
            | Some("serve", s) ->
                match Matches.tryGetWith Parse.port Ids.Port s with
                | Error msg -> UsageError(Commands.siteServe, msg)
                | Ok port ->
                    Printed(
                        SiteCommand.serve Environment.CurrentDirectory (Matches.tryString Ids.CacheDir s)
                            (Matches.getMany Ids.InputFlag s) (Matches.flag Ids.Refresh s)
                            (Matches.tryString Ids.Host s |> Option.defaultValue SiteCommand.defaultHost)
                            (port |> Option.defaultValue SiteCommand.defaultPort) (Matches.flag Ids.Cors s))
            | _ -> UsageError(Commands.site, "site needs generate or serve")
        | Some("mcp", sub) ->
            Printed(
                McpCommand.run Environment.CurrentDirectory
                    (Matches.tryString Ids.CacheDir sub) (Matches.getMany Ids.InputFlag sub) (Matches.flag Ids.Refresh sub))
        | Some("cache", sub) ->
            match Matches.subcommand sub with
            | Some("build", b) -> run Commands.cacheBuild mapCacheBuild execCacheBuildAsync b
            | Some("clear", c) -> run Commands.cacheClear mapCacheClear execCacheClearAsync c
            | _ -> UsageError(Commands.cache, "cache needs build or clear")
        | Some("completions", sub) ->
            match Matches.getWith Parse.shell Ids.Shell sub with
            | Ok shell -> Answer(Ok(0, (Completions.generate shell (App.ofCommand root)).TrimEnd('\n')))
            | Error msg -> UsageError(Commands.completions, msg)
        | Some("config", sub) ->
            match runConfig sub with
            | Ok answer -> Answer answer
            | Error msg -> UsageError(Commands.config, msg)
        | _ -> Answer(Error(1, "Invalid command"))

    [<EntryPoint>]
    let main argv =
        let args = List.ofArray argv
        // help and errors are coloured by Flap on a terminal; --no-color is read up front because help is rendered
        // before any matches exist (NO_COLOR, TERM=dumb and pipes are handled by Flap)
        let noColour = args |> List.takeWhile (fun a -> a <> "--") |> List.contains "--no-color"
        Busy.noColour <- noColour
        let root = Commands.rootWith Completions.names
        let app = App.ofCommand root |> if noColour then App.colour ColourChoice.Never else id
        let env (name: string) = Option.ofObj (Environment.GetEnvironmentVariable name)
        match Complete.respond env args app with
        | Some completions ->
            Console.Write completions
            0
        | None ->
            let outTty, errTty = not Console.IsOutputRedirected, not Console.IsErrorRedirected
            let render = App.renderErrorWith env outTty errTty app
            match App.tryParseWith env args app with
            | Error(DisplayHelp _ | DisplayVersion _ as e) ->
                printfn "%s" (render e)
                0
            | Error e ->
                // every usage mistake exits 1 (Flap's own code is clap's 2)
                eprintfn "%s" (render e)
                1
            | Ok m ->
                match dispatch root m with
                | Answer(Ok(code, message)) ->
                    printfn "%s" message
                    code
                | Answer(Error(code, msg)) ->
                    eprintfn "Error: %s" msg
                    // a failed `config get` is an answer, not a usage mistake
                    if Matches.trySubcommand "config" m |> Option.isNone then
                        eprintfn "%s" (Help.usage "haya" root)
                    code
                | Printed code -> code
                | UsageError(command, msg) ->
                    eprintfn "Error: %s" msg
                    eprintfn "%s" (Help.usage ("haya " + command.Name) command)
                    1
