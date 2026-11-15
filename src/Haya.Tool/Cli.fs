namespace Haya.Tool
open Argu
open Haya.Core

module CliText =
    let includeReferencesUsage = "Also read Haya attributes from public types in referenced packages/DLLs that reference Haya"
    let includeAssemblyUsage = "Also read referenced assemblies whose name matches this pattern (* and ? wildcards). Can be repeated"
    let verboseUsage = "Print the referenced assemblies and types that were included, and at members the size of the type graph and the time spent on dependencies"
    let detailUsage = "Level of detail. systems (systems and how they connect), apps (the apps inside their systems), components (the classes inside the apps) or members (also each class's constructors, public members and dependencies). With -f html, components adds the classes to the explorer and members their constructors, members and dependencies; in the Mermaid diagram, members also draws the dependencies between classes (default: systems)"
    let describeDetailUsage = "Level of detail. apps (responsibilities, collaborators and meta), components (the same as apps today: classes are already named on each responsibility and collaborator) or members (adds each annotated class's constructors, public members and dependencies) (default: apps)"

/// The levels `describe` takes: it always holds the apps, so there is no `systems`.
type DescribeDetail =
    | Apps
    | Components
    | Members

type CrcArgs =
    | [<MainCommand; Last>] InputPath of input_path: string list
    | [<AltCommandLine("-o"); Unique>] OutputPath of output_path: string
    | [<AltCommandLine("-c")>] C4
    | [<CustomCommandLine("--include-references")>] IncludeReferences
    | [<CustomCommandLine("--include-assembly")>] IncludeAssembly of assembly_glob: string
    | [<AltCommandLine("-v")>] Verbose
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | IncludeReferences -> CliText.includeReferencesUsage
            | IncludeAssembly _ -> CliText.includeAssemblyUsage
            | Verbose -> CliText.verboseUsage
            | InputPath _ -> "Path(s) to a solution or haya describe file (json/yaml). Several can be given to build one system"
            | OutputPath _ -> "Path to output folder or file (default: ./CRC.md)"
            | C4 -> "Include diagram (markdown only). -c for C4 Level 1, -cc for C4 Level 2"

type DescribeArgs =
    | [<MainCommand; Last>] InputPath of input_path: string list
    | [<AltCommandLine("-o"); Unique>] OutputPath of output_path: string
    | [<AltCommandLine("-f")>] Format of format: DataFormat
    | [<AltCommandLine("-d")>] Detail of DescribeDetail
    | [<CustomCommandLine("--include-references")>] IncludeReferences
    | [<CustomCommandLine("--include-assembly")>] IncludeAssembly of assembly_glob: string
    | [<AltCommandLine("-v")>] Verbose
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | IncludeReferences -> CliText.includeReferencesUsage
            | IncludeAssembly _ -> CliText.includeAssemblyUsage
            | Verbose -> CliText.verboseUsage
            | Detail _ -> CliText.describeDetailUsage
            | InputPath _ -> "Path(s) to a solution or haya describe file (json/yaml). Several can be given to build one system"
            | OutputPath _ -> "Path to output folder or file (default: ./haya.json)"
            | Format _ -> "Output format. json | yaml (default: json)"
            
type BackstageArgs =
    | [<MainCommand; Last>] InputPath of input_path: string list
    | [<AltCommandLine("-o"); Unique>] OutputPath of output_path: string
    | [<AltCommandLine("-f")>] Format of format: DataFormat
    | [<CustomCommandLine("--include-references")>] IncludeReferences
    | [<CustomCommandLine("--include-assembly")>] IncludeAssembly of assembly_glob: string
    | [<AltCommandLine("-v")>] Verbose
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | IncludeReferences -> CliText.includeReferencesUsage
            | IncludeAssembly _ -> CliText.includeAssemblyUsage
            | Verbose -> CliText.verboseUsage
            | InputPath _ -> "Path(s) to a solution or haya describe file (json/yaml). Several can be given to build one system"
            | OutputPath _ -> "Path to output folder or file (default: ./backstage.yaml)"
            | Format _ -> "Output format. json | yaml (default: yaml)"

type DiagramArgs =
    | [<MainCommand; Last>] InputPath of input_path: string list
    | [<AltCommandLine("-o"); Unique>] OutputPath of output_path: string
    | [<AltCommandLine("-d")>] Detail of Detail
    | [<AltCommandLine("-f")>] DiagramFormat of DiagramFormat
    | [<CustomCommandLine("--include-references")>] IncludeReferences
    | [<CustomCommandLine("--include-assembly")>] IncludeAssembly of assembly_glob: string
    | [<AltCommandLine("-v")>] Verbose
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | IncludeReferences -> CliText.includeReferencesUsage
            | IncludeAssembly _ -> CliText.includeAssemblyUsage
            | Verbose -> CliText.verboseUsage
            | InputPath _ -> "Path(s) to a solution or haya describe file (json/yaml). Several can be given to build one system"
            | OutputPath _ -> "Path to output folder or file (default: ./c4-system-context.mermaid, or ./diagram.html for -f html)"
            | Detail _ -> CliText.detailUsage
            | DiagramFormat _ -> "Output format. mermaid | html (interactive explorer, a self-contained page) (default: mermaid)"

type DatadogArgs =
    | [<MainCommand; Last>] InputPath of input_path: string list
    | [<AltCommandLine("-o"); Unique>] OutputPath of output_path: string
    | [<AltCommandLine("-f")>] Format of format: DataFormat
    | [<CustomCommandLine("--include-references")>] IncludeReferences
    | [<CustomCommandLine("--include-assembly")>] IncludeAssembly of assembly_glob: string
    | [<AltCommandLine("-v")>] Verbose
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | IncludeReferences -> CliText.includeReferencesUsage
            | IncludeAssembly _ -> CliText.includeAssemblyUsage
            | Verbose -> CliText.verboseUsage
            | InputPath _ -> "Path(s) to a solution or haya describe file (json/yaml). Several can be given to build one system"
            | OutputPath _ -> "Path to output folder or file (default: ./entity.datadog.yaml)"
            | Format _ -> "Output format. json | yaml (default: yaml)"

type IndexArgs =
    | [<MainCommand; Last>] InputPath of input_path: string list
    | [<AltCommandLine("-o"); CustomCommandLine("--index")>] IndexDir of dir: string
    | [<CustomCommandLine("--search")>] Search of mode: string
    | [<CustomCommandLine("--include-references")>] IncludeReferences
    | [<CustomCommandLine("--include-assembly")>] IncludeAssembly of assembly_glob: string
    | [<AltCommandLine("-v")>] Verbose
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | Search _ -> "Search mode: lexical (default) | hybrid (experimental: also builds a semantic index; downloads a ~32 MB model once)"
            | InputPath _ -> "Solutions and/or haya describe files (json/yaml) to index. Several can be given; one solution is one app"
            | IndexDir _ -> "Index directory (default: .haya/index, or index.path in config)"
            | IncludeReferences -> CliText.includeReferencesUsage
            | IncludeAssembly _ -> CliText.includeAssemblyUsage
            | Verbose -> CliText.verboseUsage

module QueryText =
    let index = "Index directory (default: .haya/index, or index.path in config)"
    let input = "Solution or describe file to build the index from when there is none. Repeatable"
    let refresh = "Rebuild the index from its inputs before answering"
    let json = "Output JSON instead of compact text"
    let limit = "Most results to return (default: 20)"
    let offset = "Results to skip, for paging (default: 0)"

type FindArgs =
    | [<MainCommand>] Terms of terms: string list
    | [<CustomCommandLine("--kind")>] Kind of kind: string
    | [<CustomCommandLine("--system")>] Sys of system: string
    | [<CustomCommandLine("--owner")>] Owner of owner: string
    | [<CustomCommandLine("--lifecycle")>] Lifecycle of stage: string
    | [<CustomCommandLine("--index")>] IndexDir of dir: string
    | [<CustomCommandLine("--input")>] Input of path: string
    | [<CustomCommandLine("--mode")>] Mode of mode: string
    | Refresh
    | Json
    | Limit of n: int
    | Offset of n: int
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | Mode _ -> "lexical | hybrid. Default: the mode the index was built with (haya index --search)"
            | Terms _ -> "Words to rank entities by (names, responsibilities, owners, member names, lifecycle). Optional when --kind, --system, --owner or --lifecycle is given"
            | Kind _ -> "Only system | app | person | type"
            | Sys _ -> "Only entities in this system (case-insensitive)"
            | Owner _ -> "Only entities with this owner (case-insensitive)"
            | Lifecycle _ -> "Only apps at this lifecycle stage, e.g. production | deprecated (case-insensitive)"
            | IndexDir _ -> QueryText.index
            | Input _ -> QueryText.input
            | Refresh -> QueryText.refresh
            | Json -> QueryText.json
            | Limit _ -> QueryText.limit
            | Offset _ -> QueryText.offset

type NeighboursArgs =
    | [<MainCommand>] Id of id: string
    | [<CustomCommandLine("--direction")>] Direction of way: string
    | [<CustomCommandLine("--edges")>] Edges of kinds: string option
    | [<CustomCommandLine("--depth")>] Depth of n: int
    | [<CustomCommandLine("--index")>] IndexDir of dir: string
    | [<CustomCommandLine("--input")>] Input of path: string
    | Refresh
    | Json
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | Id _ -> "Entity id from find, e.g. t:Example.CreditCardPaymentUsecase or app:PaymentsApi"
            | Direction _ -> "out | in | both (default: both)"
            | Edges _ -> "Comma-separated link kinds: contains,references,inherits,dependsOn,collaborates (bare --edges or omitted: all)"
            | Depth _ -> "1 or 2 hops (default: 1)"
            | IndexDir _ -> QueryText.index
            | Input _ -> QueryText.input
            | Refresh -> QueryText.refresh
            | Json -> QueryText.json

type GetArgs =
    | [<MainCommand>] Id of id: string
    | Full
    | [<CustomCommandLine("--index")>] IndexDir of dir: string
    | [<CustomCommandLine("--input")>] Input of path: string
    | Refresh
    | Json
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | Id _ -> "Entity id from find"
            | Full -> "Also list members, constructors and every link at depth 1"
            | IndexDir _ -> QueryText.index
            | Input _ -> QueryText.input
            | Refresh -> QueryText.refresh
            | Json -> QueryText.json

type ImpactArgs =
    | [<MainCommand>] Id of id: string
    | [<CustomCommandLine("--index")>] IndexDir of dir: string
    | [<CustomCommandLine("--input")>] Input of path: string
    | [<CustomCommandLine("--through-events")>] ThroughEvents
    | Refresh
    | Json
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | ThroughEvents -> "Also count the apps that consume events an affected app publishes (publish or consume is read from the collaborator's description)"
            | Id _ -> "App, system or type id from find"
            | IndexDir _ -> QueryText.index
            | Input _ -> QueryText.input
            | Refresh -> QueryText.refresh
            | Json -> QueryText.json

type QueryArgs =
    | [<CliPrefix(CliPrefix.None)>] Find of ParseResults<FindArgs>
    | [<CliPrefix(CliPrefix.None)>] Neighbours of ParseResults<NeighboursArgs>
    | [<CliPrefix(CliPrefix.None)>] Get of ParseResults<GetArgs>
    | [<CliPrefix(CliPrefix.None)>] Impact of ParseResults<ImpactArgs>
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | Find _ -> "Ranked search of systems, apps and types: find <terms...> [--kind k] [--system s] [--owner o] [--lifecycle l] (terms optional with a filter)"
            | Neighbours _ -> "Links around an entity as a tree: neighbours <id> [--direction out|in|both] [--edges kinds] [--depth 1|2]"
            | Get _ -> "Details of one entity: get <id> [--full]"
            | Impact _ -> "Apps and teams affected if an app goes down, and why: impact <id> [--through-events]"

type ConfigArgs =
    | [<MainCommand>] Words of words: string list
    | Local
    | Global
    | [<CustomCommandLine("--show-origin")>] ShowOrigin
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | Words _ -> "list | get <key> | set <key> <value> | unset <key>"
            | Local -> "Read or write the nearest .haya/config.json (set and unset default to it; for a new file, the current directory)"
            | Global -> "Read or write the global file in the OS config directory (haya/config.json)"
            | ShowOrigin -> "With list: show which file or environment variable each value comes from"

type CliArguments =
    | [<CliPrefix(CliPrefix.None)>] Config of ParseResults<ConfigArgs>
    | [<CliPrefix(CliPrefix.None)>] Crc of ParseResults<CrcArgs>
    | [<CliPrefix(CliPrefix.None)>] Describe of ParseResults<DescribeArgs>
    | [<CliPrefix(CliPrefix.None)>] Backstage of ParseResults<BackstageArgs>
    | [<CliPrefix(CliPrefix.None)>] Datadog of ParseResults<DatadogArgs>
    | [<CliPrefix(CliPrefix.None)>] Diagram of ParseResults<DiagramArgs>
    | [<CliPrefix(CliPrefix.None)>] Index of ParseResults<IndexArgs>
    | [<CliPrefix(CliPrefix.None)>] Query of ParseResults<QueryArgs>
    interface IArgParserTemplate with
        member s.Usage =
            match s with
            | Config _ -> "Get and set configuration (env vars, .haya/config.json, global config)"
            | Crc _ -> "Generate Components, Responsibilities, and Collaborator documentation"
            | Describe _ -> "Generate Haya solution description"
            | Backstage _ -> "Generate Backstage catalog data"
            | Datadog _ -> "Generate Datadog Software Catalog entities"
            | Diagram _ -> "Generate diagram files"
            | Index _ -> "Build the code and architecture index that `query` reads (default .haya/index)"
            | Query _ -> "Ask the index: find <terms>, neighbours <id>, get <id>, impact <id>. Compact text for coding agents, --json for tools"

module Cli =
    open Haya.Core.Analysis
    open Haya.Roslyn
    open Haya.Tool.Inputs
    open System
    open System.Threading.Tasks
    
    let defaultFile format filename =
        match format with
        | DataFormat.Json -> $"./{filename}.json"
        | DataFormat.Yaml -> $"./{filename}.yaml"
    
    let private dataFormatOf (name: string) = if name = "json" then DataFormat.Json else DataFormat.Yaml

    /// The configuration for commands run in `currentDir`; a broken file or variable stops the command with its message.
    let private loadConfig (currentDir: string) (fail: string -> Config.Resolved) : Config.Resolved =
        match Config.load currentDir with
        | Ok cfg ->
            for w in cfg.Warnings do eprintfn "Warning: %s" w
            cfg
        | Error m -> fail m

    /// Command line values beat configuration; the two lists are joined.
    let private referenceSettings (cfg: Config.Resolved) (includeFlag: bool) (globs: string list) =
        let include' = includeFlag || (Config.flag cfg "dotnet.references.include" = Some true)
        include', (globs @ Config.list cfg "dotnet.references.assemblies") |> List.distinct

    let private inputList (inputs: string list) (raise': string -> list<string>) =
        if List.isEmpty inputs then raise' "At least one input path is required" else inputs

    let (|IsDescribeCommand|_|) (parserResults: ParseResults<CliArguments>) : (DescribeCommand * AnalysisOptions) option =
        if parserResults.Contains(CliArguments.Describe) then
            let currentDir = Environment.CurrentDirectory
            let pr = parserResults.GetResult(CliArguments.Describe)
            let cfg = loadConfig currentDir pr.Raise
            let sln = inputList (pr.GetResults(DescribeArgs.InputPath) |> List.concat) (fun m -> pr.Raise m)
            let format =
                pr.TryGetResult(DescribeArgs.Format)
                |> Option.orElse (Config.format cfg "describe" [ "json"; "yaml" ] |> Option.map dataFormatOf)
                |> Option.defaultValue DataFormat.Json
            //todo: check if output path is a file or a directory
            let outputPath: string =
                pr.TryGetResult(DescribeArgs.OutputPath)
                |> Option.defaultWith (fun () -> Config.outputPath cfg "describe" (defaultFile format "haya"))
            let detail =
                match pr.TryGetResult(DescribeArgs.Detail) with
                | Some DescribeDetail.Apps -> Detail.Apps
                | Some DescribeDetail.Components -> Detail.Components
                | Some DescribeDetail.Members -> Detail.Members
                | None -> Config.detail cfg "describe.detail" |> Option.defaultValue Detail.Apps
            let includeRefs, globs = referenceSettings cfg (pr.Contains DescribeArgs.IncludeReferences) (pr.GetResults DescribeArgs.IncludeAssembly)
            let options = analysisOptions includeRefs globs (pr.Contains DescribeArgs.Verbose)
            Some ({ InputPaths = sln
                    OutputPath = outputPath
                    Format = format
                    Detail = detail
                    CurrentDirectory = currentDir }, { options with Members = detail = Detail.Members })
        else None
           
    let execDescribeAsync (cmd: DescribeCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadApps options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            let apps = loaded.Apps
            return
                Describe.serialize cmd apps
                |> IO.write cmd.OutputPath |> function
                    | Ok _ -> Ok(0, $"Describe successfully generated from {pathToSln}")
                    | Error e -> Error(1, e)
    }
    
    let (|IsCrcCommand|_|) (parserResults: ParseResults<CliArguments>) : (CrcCommand * AnalysisOptions) option =
        if parserResults.Contains(CliArguments.Crc) then
            let currentDir = Environment.CurrentDirectory
            let pr = parserResults.GetResult(CliArguments.Crc)
            let cfg = loadConfig currentDir pr.Raise
            let sln = inputList (pr.GetResults(CrcArgs.InputPath) |> List.concat) (fun m -> pr.Raise m)
            let outputPath: string =
                pr.TryGetResult(CrcArgs.OutputPath) |> Option.defaultWith (fun () -> Config.outputPath cfg "crc" "./CRC.md")
            let c4 = pr.GetResults(CrcArgs.C4) |> List.length
            // -c on the command line decides; without it crc.diagram does
            let includeL1Diagram, includeL2Diagram =
                if c4 > 0 then true, c4 > 1 else Config.crcDiagrams cfg |> Option.defaultValue (false, false)
            let includeRefs, globs = referenceSettings cfg (pr.Contains CrcArgs.IncludeReferences) (pr.GetResults CrcArgs.IncludeAssembly)
            let options = analysisOptions includeRefs globs (pr.Contains CrcArgs.Verbose)
            Some ({ InputPaths = sln; OutputPath = outputPath
                    IncludeL1Diagram = includeL1Diagram
                    IncludeL2Diagram = includeL2Diagram
                    CurrentDirectory = currentDir }, options)
        else None

    let execCrcAsync (cmd: CrcCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadApps options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            let apps = loaded.Apps
            return
                Crc.sprintMarkdown cmd apps
                |> IO.write cmd.OutputPath |> function
                | Ok _ -> Ok(0, $"CRC successfully generated from {pathToSln}")
                | Error e -> Error(1, e)
    }
    
    let (|IsBackstageCommand|_|) (parserResults: ParseResults<CliArguments>) : (BackstageCommand * AnalysisOptions) option =
        if parserResults.Contains(CliArguments.Backstage) then
            let currentDir = Environment.CurrentDirectory
            let pr = parserResults.GetResult(CliArguments.Backstage)
            let cfg = loadConfig currentDir pr.Raise
            let sln = inputList (pr.GetResults(BackstageArgs.InputPath) |> List.concat) (fun m -> pr.Raise m)
            let format =
                pr.TryGetResult(BackstageArgs.Format)
                |> Option.orElse (Config.format cfg "backstage" [ "json"; "yaml" ] |> Option.map dataFormatOf)
                |> Option.defaultValue DataFormat.Yaml
            let outputPath: string =
                pr.TryGetResult(BackstageArgs.OutputPath)
                |> Option.defaultWith (fun () -> Config.outputPath cfg "backstage" (defaultFile format "backstage"))
            let includeRefs, globs = referenceSettings cfg (pr.Contains BackstageArgs.IncludeReferences) (pr.GetResults BackstageArgs.IncludeAssembly)
            let options = analysisOptions includeRefs globs (pr.Contains BackstageArgs.Verbose)
            Some ({ InputPaths = sln
                    OutputPath = outputPath
                    Format = format
                    CurrentDirectory = currentDir }, options)
        else None
        
    let execBackstageAsync (cmd: BackstageCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadApps options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            let apps = loaded.Apps
            return
                Backstage.generateCatalog cmd apps
                |> IO.write cmd.OutputPath
                |> function
                | Ok _ -> Ok(0, $"Backstage successfully generated from {pathToSln}")
                | Error e -> Error(1, e)
    }
    
    let (|IsDatadogCommand|_|) (parserResults: ParseResults<CliArguments>) : (DatadogCommand * AnalysisOptions) option =
        if parserResults.Contains(CliArguments.Datadog) then
            let currentDir = Environment.CurrentDirectory
            let pr = parserResults.GetResult(CliArguments.Datadog)
            let cfg = loadConfig currentDir pr.Raise
            let sln = inputList (pr.GetResults(DatadogArgs.InputPath) |> List.concat) (fun m -> pr.Raise m)
            let format =
                pr.TryGetResult(DatadogArgs.Format)
                |> Option.orElse (Config.format cfg "datadog" [ "json"; "yaml" ] |> Option.map dataFormatOf)
                |> Option.defaultValue DataFormat.Yaml
            let outputPath: string =
                pr.TryGetResult(DatadogArgs.OutputPath)
                |> Option.defaultWith (fun () -> Config.outputPath cfg "datadog" (defaultFile format "entity.datadog"))
            let includeRefs, globs = referenceSettings cfg (pr.Contains DatadogArgs.IncludeReferences) (pr.GetResults DatadogArgs.IncludeAssembly)
            let options = analysisOptions includeRefs globs (pr.Contains DatadogArgs.Verbose)
            Some ({ InputPaths = sln
                    OutputPath = outputPath
                    Format = format
                    CurrentDirectory = currentDir }, options)
        else None

    let execDatadogAsync (cmd: DatadogCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadApps options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            let apps = loaded.Apps
            return
                Datadog.generateCatalog cmd apps
                |> IO.write cmd.OutputPath
                |> function
                | Ok _ -> Ok(0, $"Datadog successfully generated from {pathToSln}")
                | Error e -> Error(1, e)
    }

    let (|IsDiagramCommand|_|) (parserResults: ParseResults<CliArguments>) : (DiagramCommand * AnalysisOptions) option =
        if parserResults.Contains(CliArguments.Diagram) then
            let currentDir = Environment.CurrentDirectory
            let pr = parserResults.GetResult(CliArguments.Diagram)
            let cfg = loadConfig currentDir pr.Raise
            let sln = inputList (pr.GetResults(DiagramArgs.InputPath) |> List.concat) (fun m -> pr.Raise m)
            let detail =
                pr.TryGetResult(DiagramArgs.Detail)
                |> Option.orElse (Config.detail cfg "diagram.detail")
                |> Option.defaultValue Detail.Systems
            let diagramFormat =
                pr.TryGetResult(DiagramArgs.DiagramFormat)
                |> Option.orElse (Config.format cfg "diagram" [ "mermaid"; "html" ] |> Option.map (fun f -> if f = "html" then DiagramFormat.Html else DiagramFormat.Mermaid))
                |> Option.defaultValue DiagramFormat.Mermaid
            let defaultOutput = match diagramFormat with | DiagramFormat.Html -> "./diagram.html" | DiagramFormat.Mermaid -> "./c4-system-context.mermaid"
            let outputPath: string =
                pr.TryGetResult(DiagramArgs.OutputPath) |> Option.defaultWith (fun () -> Config.outputPath cfg "diagram" defaultOutput)
            let includeRefs, globs = referenceSettings cfg (pr.Contains DiagramArgs.IncludeReferences) (pr.GetResults DiagramArgs.IncludeAssembly)
            let options = analysisOptions includeRefs globs (pr.Contains DiagramArgs.Verbose)
            Some ({ InputPaths = sln
                    OutputPath = outputPath
                    Detail = detail
                    DiagramFormat = diagramFormat
                    Viewer = Config.viewer cfg
                    CurrentDirectory = currentDir }, { options with Members = detail = Detail.Members })
        else None
        
    let execDiagramAsync (cmd: DiagramCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadApps options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            let apps = loaded.Apps
            return
                Diagram.generateDiagram cmd apps
                |> IO.write cmd.OutputPath
                |> function
                | Ok _ -> Ok(0, $"Diagram successfully generated from {pathToSln}")
                | Error e -> Error(1, e)    
    }

    /// `haya config list | get | set | unset`. Needs no analysis, so it has its own entry rather than an active pattern with options.
    let (|IsConfigCommand|_|) (parserResults: ParseResults<CliArguments>) : Result<int * string, int * string> option =
        if parserResults.Contains(CliArguments.Config) then
            let currentDir = Environment.CurrentDirectory
            let pr = parserResults.GetResult(CliArguments.Config)
            let words = pr.GetResults(ConfigArgs.Words) |> List.concat
            let isGlobal = pr.Contains ConfigArgs.Global
            let isLocal = pr.Contains ConfigArgs.Local
            if isGlobal && isLocal then pr.Raise "Use either --local or --global, not both"
            let target = Config.targetFile currentDir isGlobal
            let ofResult (r: Result<string, string>) (message: string -> string) =
                match r with
                | Ok file -> Ok (0, message file)
                | Error m -> Error (1, m)
            let loaded () = Config.load currentDir
            let result =
                match words with
                | [ "list" ] ->
                    loaded () |> Result.map (fun cfg -> 0, String.concat "\n" (Config.lines cfg (pr.Contains ConfigArgs.ShowOrigin)))
                    |> Result.mapError (fun m -> 1, m)
                | [ "get"; key ] ->
                    let value = if isGlobal || isLocal then Config.getFrom target key else loaded () |> Result.bind (fun cfg -> Config.get cfg key)
                    match value with
                    | Ok (Some v) -> Ok (0, v)
                    | Ok None -> Error (1, $"{key} is not set")
                    | Error m -> Error (1, m)
                | [ "set"; key; value ] -> ofResult (Config.set target key value) (fun f -> $"{key} = {value} ({f})")
                | [ "unset"; key ] -> ofResult (Config.unset target key) (fun f -> $"Removed {key} ({f})")
                | _ -> pr.Raise "Usage: haya config list | get <key> | set <key> <value> | unset <key>"
            Some result
        else None


    // ------------------------------------------------------------------------------------------ index and query

    let private indexDirOf (cfg: Config.Resolved) (flag: string option) =
        flag |> Option.orElse (Config.text cfg "index.path") |> Option.defaultValue IndexStore.defaultDir

    /// `haya index [--index dir] <inputs...>`.
    let (|IsIndexCommand|_|) (parserResults: ParseResults<CliArguments>) : (unit -> Task<Result<int * string, int * string>>) option =
        if parserResults.Contains(CliArguments.Index) then
            let currentDir = Environment.CurrentDirectory
            let pr = parserResults.GetResult(CliArguments.Index)
            let cfg = loadConfig currentDir pr.Raise
            let inputs = inputList (pr.GetResults(IndexArgs.InputPath) |> List.concat) (fun m -> pr.Raise m)
            let dir = indexDirOf cfg (pr.TryGetResult IndexArgs.IndexDir)
            let includeRefs, globs = referenceSettings cfg (pr.Contains IndexArgs.IncludeReferences) (pr.GetResults IndexArgs.IncludeAssembly)
            let options = analysisOptions includeRefs globs (pr.Contains IndexArgs.Verbose)
            let search = pr.GetResult(IndexArgs.Search, "lexical").ToLowerInvariant()
            if not (List.contains search IndexStore.searchModes) then pr.Raise $"Unknown --search '{search}'. Use lexical | hybrid"
            Some (fun () -> task {
                let watch = Diagnostics.Stopwatch.StartNew()
                match! IndexStore.build dir options search currentDir inputs with
                | Error e -> return Error (1, e)
                | Ok (store, docs) ->
                    let links = store.Index.Links.Length
                    return Ok (0, $"Indexed {store.Index.Entities.Length} entities, {links} links, {docs} docs ({search} search) in {watch.ElapsedMilliseconds} ms -> {dir}")
            })
        else None

    let private fail (message: string) : Result<int * string, int * string> = Error (1, message)

    /// "No entity <id>. Try: haya query find <name>" and up to 5 ids containing the text.
    let private unknownEntity (store: IndexStore.Store) (id: string) =
        let text = (if id.Contains ':' then id.Substring(id.IndexOf ':' + 1) else id).ToLowerInvariant()
        let similar =
            store.Index.Entities
            |> List.filter (fun e -> text <> "" && e.Id.ToLowerInvariant().Contains text)
            |> List.truncate 5
            |> List.map (_.Id)
        let hint = if similar.IsEmpty then "" else "\nDid you mean: " + String.concat ", " similar
        fail $"No entity {id}. Try: haya query find <name>{hint}"

    let private withStore (dir: string) (refresh: bool) (inputs: string list) (cfg: Config.Resolved) (run: IndexStore.Store -> Result<int * string, int * string>) = task {
        let currentDir = Environment.CurrentDirectory
        let includeRefs, globs = referenceSettings cfg false []
        let options = analysisOptions includeRefs globs false
        match! IndexStore.loadOrBuild dir refresh options currentDir inputs (Config.list cfg "index.inputs") with
        | Error e -> return fail e
        | Ok store -> return run store
    }

    let private textOut (store: IndexStore.Store) (body: string) = Ok (0, IndexStore.header store + "\n" + body)

    /// `haya <command> --help` (and `haya query <sub> --help`): the usage of the deepest command asked for, before any
    /// validation of its arguments runs (a missing input path or search term would otherwise win over the help).
    let (|IsSubcommandHelp|_|) (parserResults: ParseResults<CliArguments>) : string option =
        let usage (r: ParseResults<'T>) = if r.IsUsageRequested then Some (r.Parser.PrintUsage()) else None
        match parserResults.TryGetSubCommand() with
        | Some (CliArguments.Config r) -> usage r
        | Some (CliArguments.Crc r) -> usage r
        | Some (CliArguments.Describe r) -> usage r
        | Some (CliArguments.Backstage r) -> usage r
        | Some (CliArguments.Datadog r) -> usage r
        | Some (CliArguments.Diagram r) -> usage r
        | Some (CliArguments.Index r) -> usage r
        | Some (CliArguments.Query q) ->
            let sub =
                match q.TryGetSubCommand() with
                | Some (QueryArgs.Find r) -> usage r
                | Some (QueryArgs.Neighbours r) -> usage r
                | Some (QueryArgs.Get r) -> usage r
                | Some (QueryArgs.Impact r) -> usage r
                | None -> None
            sub |> Option.orElse (usage q)
        | None -> None

    /// `haya query find | neighbours | get`.
    let (|IsQueryCommand|_|) (parserResults: ParseResults<CliArguments>) : (unit -> Task<Result<int * string, int * string>>) option =
        if parserResults.Contains(CliArguments.Query) then
            let currentDir = Environment.CurrentDirectory
            let qr = parserResults.GetResult(CliArguments.Query)
            let cfg = loadConfig currentDir qr.Raise
            let positional (xs: string list) (what: string) =
                match xs with
                | [] -> qr.Raise $"{what} is required"
                | xs -> xs
            match qr.TryGetSubCommand() with
            | Some (QueryArgs.Find pr) ->
                let terms = pr.GetResults FindArgs.Terms |> List.concat |> String.concat " "
                if terms.Trim() = "" && not (pr.Contains FindArgs.Kind || pr.Contains FindArgs.Sys || pr.Contains FindArgs.Owner || pr.Contains FindArgs.Lifecycle) then
                    qr.Raise "Search terms are required (or a filter: --kind, --system, --owner, --lifecycle)"
                let kind =
                    pr.TryGetResult FindArgs.Kind
                    |> Option.map (fun k ->
                        match Index.EntityKind.tryParse k with
                        | Some k -> k
                        | None -> pr.Raise $"Unknown --kind '{k}'. Use system | app | person | type")
                let limit = pr.GetResult(FindArgs.Limit, 20)
                let offset = pr.GetResult(FindArgs.Offset, 0)
                let json = pr.Contains FindArgs.Json
                let mode =
                    pr.TryGetResult FindArgs.Mode
                    |> Option.map (fun m ->
                        let m = m.ToLowerInvariant()
                        if List.contains m IndexStore.searchModes then m else pr.Raise $"Unknown --mode '{m}'. Use lexical | hybrid")
                Some (fun () ->
                    withStore (indexDirOf cfg (pr.TryGetResult FindArgs.IndexDir)) (pr.Contains FindArgs.Refresh) (pr.GetResults FindArgs.Input) cfg (fun store ->
                        let hits, total = IndexStore.find store terms kind (pr.TryGetResult FindArgs.Sys) (pr.TryGetResult FindArgs.Owner) (pr.TryGetResult FindArgs.Lifecycle) mode limit offset
                        if json then Ok (0, Index.findJson hits total offset)
                        else textOut store (Index.renderFind hits total offset)))
            | Some (QueryArgs.Neighbours pr) ->
                let id = positional (pr.GetResults NeighboursArgs.Id) "An entity id" |> List.head
                let way =
                    match pr.TryGetResult NeighboursArgs.Direction with
                    | None -> Index.Both
                    | Some w -> Index.Way.tryParse w |> Option.defaultWith (fun () -> pr.Raise $"Unknown --direction '{w}'. Use out | in | both")
                let kinds =
                    match pr.TryGetResult NeighboursArgs.Edges |> Option.flatten with
                    | None -> [ Index.Contains; Index.References; Index.Inherits; Index.DependsOn; Index.Collaborates ]
                    | Some es ->
                        es.Split([| ','; ' ' |], StringSplitOptions.RemoveEmptyEntries)
                        |> Array.map (fun k -> Index.LinkKind.tryParse k |> Option.defaultWith (fun () -> pr.Raise $"Unknown edge kind '{k}'. Use contains,references,inherits,dependsOn,collaborates"))
                        |> List.ofArray
                let depth = pr.GetResult(NeighboursArgs.Depth, 1)
                if depth < 1 || depth > 2 then pr.Raise "--depth must be 1 or 2"
                let json = pr.Contains NeighboursArgs.Json
                Some (fun () ->
                    withStore (indexDirOf cfg (pr.TryGetResult NeighboursArgs.IndexDir)) (pr.Contains NeighboursArgs.Refresh) (pr.GetResults NeighboursArgs.Input) cfg (fun store ->
                        match Index.neighbours store.Index id way kinds depth with
                        | None -> unknownEntity store id
                        | Some tree ->
                            if json then Ok (0, Index.neighboursJson tree) else textOut store (Index.renderNeighbours tree)))
            | Some (QueryArgs.Get pr) ->
                let id = positional (pr.GetResults GetArgs.Id) "An entity id" |> List.head
                let full = pr.Contains GetArgs.Full
                let json = pr.Contains GetArgs.Json
                Some (fun () ->
                    withStore (indexDirOf cfg (pr.TryGetResult GetArgs.IndexDir)) (pr.Contains GetArgs.Refresh) (pr.GetResults GetArgs.Input) cfg (fun store ->
                        match Index.tryFind store.Index id with
                        | None -> unknownEntity store id
                        | Some e ->
                            let links = Index.links store.Index id
                            if json then Ok (0, Index.getJson e links full) else textOut store (Index.renderGet e links full)))
            | Some (QueryArgs.Impact pr) ->
                let id = positional (pr.GetResults ImpactArgs.Id) "An entity id" |> List.head
                let json = pr.Contains ImpactArgs.Json
                Some (fun () ->
                    withStore (indexDirOf cfg (pr.TryGetResult ImpactArgs.IndexDir)) (pr.Contains ImpactArgs.Refresh) (pr.GetResults ImpactArgs.Input) cfg (fun store ->
                        match Index.impactWith { ThroughEvents = pr.Contains ImpactArgs.ThroughEvents } store.Index id with
                        | None -> unknownEntity store id
                        | Some i -> if json then Ok (0, Index.impactJson i) else textOut store (Index.renderImpact i)))
            | None -> qr.Raise "Usage: haya query find <terms...> | neighbours <id> | get <id> | impact <id>"
        else None
