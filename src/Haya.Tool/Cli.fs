namespace Haya.Tool

open Flap
open Haya.Cli
open Haya.Core

/// Minimal `result` computation expression (FSharp.Core has none).
[<AutoOpen>]
module ResultBuilder =
    type ResultBuilder() =
        member _.Bind(r: Result<'a, 'e>, f: 'a -> Result<'b, 'e>) = Result.bind f r
        member _.Return(x: 'a) : Result<'a, 'e> = Ok x
        member _.ReturnFrom(r: Result<'a, 'e>) = r
    let result = ResultBuilder()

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

    /// Command line values beat configuration; the two lists are joined.
    let referenceSettings (cfg: Config.Resolved) (includeFlag: bool) (globs: string list) =
        let include' = includeFlag || (Config.flag cfg "dotnet.references.include" = Some true)
        include', (globs @ Config.list cfg "dotnet.references.assemblies") |> List.distinct

    /// A parsed value from the matches; a bad value is a usage error.
    let private opt (parse: string -> Result<'a, string>) (id: string) (m: Matches) = Matches.tryGetWith parse id m

    /// The configuration for `currentDir`, as a usage error when a file or variable is broken.
    let configOf (currentDir: string) : Result<Config.Resolved, string> =
        match Config.load currentDir with
        | Ok cfg ->
            for w in cfg.Warnings do eprintfn "Warning: %s" w
            Ok cfg
        | Error m -> Error m

    /// `loadApps` with the spinner on stderr (see `Busy`): a phase label while solutions open and projects are analysed, warnings
    /// printed above it. Off a terminal it prints nothing extra, as before.
    let private loadWithStatus (options: AnalysisOptions) (currentDirectory: string) (paths: string list) : Task<Result<Loaded, string>> =
        let names = paths |> List.map IO.Path.GetFileName |> String.concat ", "
        let sink = Busy.stderr None (Status.analysingLabel names)
        let options = { options with Phase = sink.Phase; Warn = sink.Warn }
        Busy.track sink (fun _ -> "Analysed " + names, None) ("Analysing " + names + " failed") (fun () -> loadApps options currentDirectory paths)

    /// Maps the `describe` matches (and the configuration) to the command; a bad value or configuration is a usage error.
    let mapDescribe (m: Matches) : Result<DescribeCommand * AnalysisOptions, string> =
        let currentDir = Environment.CurrentDirectory
        result {
            let! cfg = configOf currentDir
            let! formatFlag = opt Parse.dataFormat Ids.Format m
            let! detailFlag = opt Parse.describeDetail Ids.Detail m
            let sln = Matches.getMany Ids.Input m
            let format =
                formatFlag
                |> Option.orElse (Config.format cfg "describe" [ "json"; "yaml" ] |> Option.map dataFormatOf)
                |> Option.defaultValue DataFormat.Json
            //todo: check if output path is a file or a directory
            let outputPath: string =
                Matches.tryString Ids.Output m
                |> Option.defaultWith (fun () -> Config.outputPath cfg "describe" (defaultFile format "haya"))
            let detail =
                match detailFlag with
                | Some d -> d
                | None -> Config.detail cfg "describe.detail" |> Option.defaultValue Detail.Apps
            let includeRefs, globs = referenceSettings cfg (Matches.flag Ids.IncludeReferences m) (Matches.getMany Ids.IncludeAssembly m)
            let options = analysisOptions includeRefs globs (Matches.flag Ids.Verbose m) |> withRepository (Config.repository cfg)
            return ({ InputPaths = sln
                      OutputPath = outputPath
                      Format = format
                      Detail = detail
                      CurrentDirectory = currentDir }, { options with Members = detail = Detail.Members; Metrics = Matches.flag Ids.Metrics m })
        }
           
    let execDescribeAsync (cmd: DescribeCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadWithStatus options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            let apps = loaded.Apps
            return
                Describe.serialize cmd apps
                |> IO.write cmd.OutputPath |> function
                    | Ok _ -> Ok(0, $"Describe successfully generated from {pathToSln}")
                    | Error e -> Error(1, e)
    }
    
    let mapCrc (m: Matches) : Result<CrcCommand * AnalysisOptions, string> =
        let currentDir = Environment.CurrentDirectory
        result {
            let! cfg = configOf currentDir
            let sln = Matches.getMany Ids.Input m
            let outputPath: string =
                Matches.tryString Ids.Output m |> Option.defaultWith (fun () -> Config.outputPath cfg "crc" "./CRC.md")
            let c4 = Matches.count Ids.C4 m
            // -c on the command line decides; without it crc.diagram does
            let includeL1Diagram, includeL2Diagram =
                if c4 > 0 then true, c4 > 1 else Config.crcDiagrams cfg |> Option.defaultValue (false, false)
            let includeRefs, globs = referenceSettings cfg (Matches.flag Ids.IncludeReferences m) (Matches.getMany Ids.IncludeAssembly m)
            let options = analysisOptions includeRefs globs (Matches.flag Ids.Verbose m) |> withRepository (Config.repository cfg)
            return ({ InputPaths = sln; OutputPath = outputPath
                      IncludeL1Diagram = includeL1Diagram
                      IncludeL2Diagram = includeL2Diagram
                      CurrentDirectory = currentDir }, options)
        }

    let execCrcAsync (cmd: CrcCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadWithStatus options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            let apps = loaded.Apps
            return
                Crc.sprintMarkdown cmd apps
                |> IO.write cmd.OutputPath |> function
                | Ok _ -> Ok(0, $"CRC successfully generated from {pathToSln}")
                | Error e -> Error(1, e)
    }
    
    let mapBackstage (m: Matches) : Result<BackstageCommand * AnalysisOptions, string> =
        let currentDir = Environment.CurrentDirectory
        result {
            let! cfg = configOf currentDir
            let! formatFlag = opt Parse.dataFormat Ids.Format m
            let sln = Matches.getMany Ids.Input m
            let format =
                formatFlag
                |> Option.orElse (Config.format cfg "backstage" [ "json"; "yaml" ] |> Option.map dataFormatOf)
                |> Option.defaultValue DataFormat.Yaml
            let outputPath: string =
                Matches.tryString Ids.Output m
                |> Option.defaultWith (fun () -> Config.outputPath cfg "backstage" (defaultFile format "backstage"))
            let includeRefs, globs = referenceSettings cfg (Matches.flag Ids.IncludeReferences m) (Matches.getMany Ids.IncludeAssembly m)
            let options = analysisOptions includeRefs globs (Matches.flag Ids.Verbose m) |> withRepository (Config.repository cfg)
            return ({ InputPaths = sln
                      OutputPath = outputPath
                      Format = format
                      CurrentDirectory = currentDir }, options)
        }
        
    let execBackstageAsync (cmd: BackstageCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadWithStatus options cmd.CurrentDirectory cmd.InputPaths with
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
    
    let mapDatadog (m: Matches) : Result<DatadogCommand * AnalysisOptions, string> =
        let currentDir = Environment.CurrentDirectory
        result {
            let! cfg = configOf currentDir
            let! formatFlag = opt Parse.dataFormat Ids.Format m
            let sln = Matches.getMany Ids.Input m
            let format =
                formatFlag
                |> Option.orElse (Config.format cfg "datadog" [ "json"; "yaml" ] |> Option.map dataFormatOf)
                |> Option.defaultValue DataFormat.Yaml
            let outputPath: string =
                Matches.tryString Ids.Output m
                |> Option.defaultWith (fun () -> Config.outputPath cfg "datadog" (defaultFile format "entity.datadog"))
            let includeRefs, globs = referenceSettings cfg (Matches.flag Ids.IncludeReferences m) (Matches.getMany Ids.IncludeAssembly m)
            let options = analysisOptions includeRefs globs (Matches.flag Ids.Verbose m) |> withRepository (Config.repository cfg)
            return ({ InputPaths = sln
                      OutputPath = outputPath
                      Format = format
                      CurrentDirectory = currentDir }, options)
        }

    let execDatadogAsync (cmd: DatadogCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadWithStatus options cmd.CurrentDirectory cmd.InputPaths with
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

    let mapLikeC4 (m: Matches) : Result<LikeC4Command * AnalysisOptions, string> =
        let currentDir = Environment.CurrentDirectory
        result {
            let! cfg = configOf currentDir
            let! layoutFlag = opt Parse.likec4Layout Ids.Layout m
            let sln = Matches.getMany Ids.Input m
            let layout = layoutFlag |> Option.defaultValue LikeC4Layout.SingleFile
            let defaultOutput = if layout = LikeC4Layout.SplitFiles then "./likec4" else "./model.c4"
            let outputPath: string =
                Matches.tryString Ids.Output m
                |> Option.defaultWith (fun () -> Config.outputPath cfg "likec4" defaultOutput)
            let includeRefs, globs = referenceSettings cfg (Matches.flag Ids.IncludeReferences m) (Matches.getMany Ids.IncludeAssembly m)
            let options = analysisOptions includeRefs globs (Matches.flag Ids.Verbose m) |> withRepository (Config.repository cfg)
            return ({ InputPaths = sln
                      OutputPath = outputPath
                      Layout = layout
                      System = Matches.tryString Ids.SystemFilter m
                      CurrentDirectory = currentDir }, options)
        }

    let execLikeC4Async (cmd: LikeC4Command, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadWithStatus options cmd.CurrentDirectory cmd.InputPaths with
        | Error e -> return Error(1, e)
        | Ok loaded ->
            return
                LikeC4.generate cmd loaded.Apps
                |> Result.bind LikeC4.writeAll
                |> function
                | Ok _ -> Ok(0, $"LikeC4 successfully generated from {pathToSln}")
                | Error e -> Error(1, e)
    }

    let mapDiagram (m: Matches) : Result<DiagramCommand * AnalysisOptions, string> =
        let currentDir = Environment.CurrentDirectory
        result {
            let! cfg = configOf currentDir
            let! detailFlag = opt Parse.detail Ids.Detail m
            let! formatFlag = opt Parse.diagramFormat Ids.DiagramFormat m
            let sln = Matches.getMany Ids.Input m
            let detail =
                detailFlag
                |> Option.orElse (Config.detail cfg "diagram.detail")
                |> Option.defaultValue Detail.Systems
            let diagramFormat =
                formatFlag
                |> Option.orElse (Config.format cfg "diagram" [ "mermaid"; "html" ] |> Option.map (fun f -> if f = "html" then DiagramFormat.Html else DiagramFormat.Mermaid))
                |> Option.defaultValue DiagramFormat.Mermaid
            let defaultOutput = match diagramFormat with | DiagramFormat.Html -> "./diagram.html" | DiagramFormat.Mermaid -> "./c4-system-context.mermaid"
            let outputPath: string =
                Matches.tryString Ids.Output m |> Option.defaultWith (fun () -> Config.outputPath cfg "diagram" defaultOutput)
            let includeRefs, globs = referenceSettings cfg (Matches.flag Ids.IncludeReferences m) (Matches.getMany Ids.IncludeAssembly m)
            let options = analysisOptions includeRefs globs (Matches.flag Ids.Verbose m) |> withRepository (Config.repository cfg)
            return ({ InputPaths = sln
                      OutputPath = outputPath
                      Detail = detail
                      DiagramFormat = diagramFormat
                      Viewer = Config.viewer cfg
                      CurrentDirectory = currentDir }, { options with Members = detail = Detail.Members; Metrics = (diagramFormat = DiagramFormat.Html) })
        }
        
    let execDiagramAsync (cmd: DiagramCommand, options: AnalysisOptions) = task {
        let pathToSln = String.concat ", " cmd.InputPaths
        match! loadWithStatus options cmd.CurrentDirectory cmd.InputPaths with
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

    /// What `haya cache build` builds from, where and how.
    type CacheBuildCommand = { InputPaths: string list; Dir: string; Search: string; CurrentDirectory: string }

    /// Maps the `cache build` matches (and the configuration). Inputs: the arguments, else `cache.inputs`, else the single `*.sln`
    /// in the current directory; several or none is a usage error.
    let mapCacheBuild (m: Matches) : Result<CacheBuildCommand * AnalysisOptions, string> =
        let currentDir = Environment.CurrentDirectory
        result {
            let! cfg = configOf currentDir
            let! search =
                match Matches.tryString Ids.Search m |> Option.map (fun s -> s.ToLowerInvariant()) with
                | Some s when not (List.contains s IndexStore.searchModes) -> Error $"Unknown --search '{s}'. Use lexical | hybrid"
                | s -> Ok (defaultArg s "lexical")
            let dir =
                Matches.tryString Ids.CacheDir m
                |> Option.orElse (Config.text cfg "cache.path")
                |> Option.defaultValue IndexStore.defaultDir
            let! inputs =
                match [ Matches.getMany Ids.Input m; Config.list cfg "cache.inputs" ] |> List.tryFind (fun xs -> not xs.IsEmpty) with
                | Some xs -> Ok xs
                | None ->
                    match IO.Directory.GetFiles(currentDir, "*.sln") |> Array.sort |> List.ofArray with
                    | [ sln ] -> Ok [ sln ]
                    | _ -> Error "No inputs: pass solutions or describe files, set cache.inputs, or run in a directory with a single *.sln"
            let includeRefs, globs = referenceSettings cfg (Matches.flag Ids.IncludeReferences m) (Matches.getMany Ids.IncludeAssembly m)
            let options = analysisOptions includeRefs globs (Matches.flag Ids.Verbose m) |> withRepository (Config.repository cfg)
            return ({ InputPaths = inputs; Dir = dir; Search = search; CurrentDirectory = currentDir }, options)
        }

    let execCacheBuildAsync (cmd: CacheBuildCommand, options: AnalysisOptions) = task {
        let watch = Diagnostics.Stopwatch.StartNew()
        let labels = cmd.InputPaths |> List.map IO.Path.GetFileName
        // on a terminal the spinner; off one `cache build` prints nothing on stderr, as before
        let sink = Busy.stderr None (Status.buildingLine labels)
        let finish (store: IndexStore.Store, _: int) =
            Status.cachedLine store.Index.Entities.Length (Status.seconds watch.Elapsed.TotalMilliseconds), None
        let options = { options with Phase = sink.Phase; Warn = sink.Warn }
        match! Busy.track sink finish "Building the cache failed" (fun () -> IndexStore.build cmd.Dir options cmd.Search cmd.CurrentDirectory cmd.InputPaths) with
        | Error e -> return Error(1, e)
        | Ok (store, docs) ->
            return Ok(0, $"Cached {store.Index.Entities.Length} entities, {store.Index.Links.Length} links, {docs} docs ({cmd.Search} search) in {watch.ElapsedMilliseconds} ms -> {cmd.Dir}")
    }

    /// What `haya cache clear` deletes.
    type CacheClearCommand = { Dir: string }

    /// Maps the `cache clear` matches: `--cache`, else `cache.path`, else the default directory.
    let mapCacheClear (m: Matches) : Result<CacheClearCommand, string> =
        result {
            let! cfg = configOf Environment.CurrentDirectory
            let dir =
                Matches.tryString Ids.CacheDir m
                |> Option.orElse (Config.text cfg "cache.path")
                |> Option.defaultValue IndexStore.defaultDir
            return { Dir = dir }
        }

    /// A refusal is exit 1 with a message; "nothing to clear" is a success.
    let execCacheClearAsync (cmd: CacheClearCommand) = task {
        return
            match IndexStore.clear cmd.Dir with
            | IndexStore.Cleared -> Ok(0, $"Cleared {cmd.Dir}")
            | IndexStore.NothingToClear -> Ok(0, $"Nothing to clear ({cmd.Dir})")
            | IndexStore.Refused reason -> Error(1, reason)
    }

    /// `haya config list | get | set | unset`. Needs no analysis, so it has its own entry rather than a mapper with options.
    /// The outer `Error` is a usage mistake; the inner result is the answer (a failed `config get` is an answer).
    let runConfig (m: Matches) : Result<Result<int * string, int * string>, string> =
        let currentDir = Environment.CurrentDirectory
        let words = Matches.getMany Ids.Words m
        let isGlobal = Matches.flag Ids.Global m
        let isLocal = Matches.flag Ids.Local m
        if isGlobal && isLocal then Error "Use either --local or --global, not both"
        else
            let target = Config.targetFile currentDir isGlobal
            let ofResult (r: Result<string, string>) (message: string -> string) =
                match r with
                | Ok file -> Ok (0, message file)
                | Error m -> Error (1, m)
            let loaded () = Config.load currentDir
            match words with
            | [ "list" ] ->
                loaded () |> Result.map (fun cfg -> 0, String.concat "\n" (Config.lines cfg (Matches.flag Ids.ShowOrigin m)))
                |> Result.mapError (fun m -> 1, m)
                |> Ok
            | [ "get"; key ] ->
                let value = if isGlobal || isLocal then Config.getFrom target key else loaded () |> Result.bind (fun cfg -> Config.get cfg key)
                match value with
                | Ok (Some v) -> Ok (Ok (0, v))
                | Ok None -> Ok (Error (1, $"{key} is not set"))
                | Error m -> Ok (Error (1, m))
            | [ "set"; key; value ] -> Ok (ofResult (Config.set target key value) (fun f -> $"{key} = {value} ({f})"))
            | [ "unset"; key ] -> Ok (ofResult (Config.unset target key) (fun f -> $"Removed {key} ({f})"))
            | _ -> Error "Usage: haya config list | get <key> | set <key> <value> | unset <key>"
