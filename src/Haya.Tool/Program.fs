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

    let private run (command: Command) (map: Matches -> Result<'cmd, string>) (exec: 'cmd -> System.Threading.Tasks.Task<Result<int * string, int * string>>) (m: Matches) =
        match map m with
        | Ok cmd -> Answer(exec cmd |> Async.AwaitTask |> Async.RunSynchronously)
        | Error msg -> UsageError(command, msg)

    let private dispatch (m: Matches) : Outcome =
        match Matches.subcommand m with
        | Some("crc", sub) -> run Commands.crc mapCrc execCrcAsync sub
        | Some("describe", sub) -> run Commands.describe mapDescribe execDescribeAsync sub
        | Some("diagram", sub) -> run Commands.diagram mapDiagram execDiagramAsync sub
        | Some("backstage", sub) -> run Commands.backstage mapBackstage execBackstageAsync sub
        | Some("datadog", sub) -> run Commands.datadog mapDatadog execDatadogAsync sub
        | Some("index", sub) -> run Commands.index mapIndex execIndexAsync sub
        | Some("config", sub) ->
            match runConfig sub with
            | Ok answer -> Answer answer
            | Error msg -> UsageError(Commands.config, msg)
        | _ -> Answer(Error(1, "Invalid command"))

    [<EntryPoint>]
    let main argv =
        let args = List.ofArray argv
        let root = Commands.root
        let env (name: string) = Option.ofObj (Environment.GetEnvironmentVariable name)
        match Complete.respond env args root with
        | Some completions ->
            Console.Write completions
            0
        | None ->
            match Command.tryParse args root with
            | Error(DisplayHelp _ | DisplayVersion _ as e) ->
                printfn "%s" (ParseError.render e)
                0
            | Error e ->
                // every usage mistake exits 1 (Flap's own code is clap's 2)
                eprintfn "%s" (ParseError.render e)
                1
            | Ok m ->
                match dispatch m with
                | Answer(Ok(code, message)) ->
                    printfn "%s" message
                    code
                | Answer(Error(code, msg)) ->
                    eprintfn "Error: %s" msg
                    // a failed `config get` is an answer, not a usage mistake
                    if Matches.trySubcommand "config" m |> Option.isNone then
                        eprintfn "%s" (Help.usage "haya" root)
                    code
                | UsageError(command, msg) ->
                    eprintfn "Error: %s" msg
                    eprintfn "%s" (Help.usage ("haya " + command.Name) command)
                    1
