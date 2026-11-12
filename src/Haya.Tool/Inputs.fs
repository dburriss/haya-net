namespace Haya.Tool

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open System.Threading.Tasks

/// Loading the inputs of a command: describe files and analysed solutions, merged into one set of apps.
module Inputs =

    /// How a solution is analysed beyond its own source: which compiled references to read, whether to report them,
    /// whether to collect the constructors and members of the annotated classes (`Detail.Members`), and whether to
    /// keep the type graph.
    type AnalysisOptions = { References: Roslyn.ReferenceOptions; Verbose: bool; Members: bool; TypeGraph: bool }

    let analysisOptions (includeReferences: bool) (assemblyGlobs: string list) (verbose: bool) =
        { References = { Include = includeReferences; AssemblyGlobs = assemblyGlobs }; Verbose = verbose; Members = false; TypeGraph = false }

    /// The merged apps, and the type graph of each analysed solution as (app name, nodes, edges). The app name is the one
    /// in the app's Meta, or "" when it has none. A describe file has no type graph.
    type Loaded = { Apps: App list; TypeGraphs: (string * TypeNode list * TypeEdge list) list }

    /// The apps of one input: a haya describe file (json/yaml) or an analysed solution (one app).
    let private loadOne (options: AnalysisOptions) (currentDirectory: string) (path: string) : Task<Result<App list * (string * TypeNode list * TypeEdge list) list, string>> = task {
        if not (IO.fileExists path) then return Error $"Input not found: {path}"
        elif Decode.isDescribeFile path then
            return Decode.apps path (IO.readAllText path) |> Result.map (fun apps -> apps, [])
        else
            let! sln = path |> Roslyn.openSolution
            let depth : Descriptors.AnalysisDepth = { Members = options.Members; TypeGraph = options.TypeGraph }
            let! analysis = sln |> Descriptors.getAnalysisWithOptions depth options.References currentDirectory Descriptors.attributeNames
            if options.Verbose then
                for (assembly, typeName) in analysis.Referenced do
                    printfn "Including %s: %s" assembly typeName
                match analysis.Dependencies with
                | Some d -> printfn "Dependencies: %d types, %d edges in %d ms" d.Types d.Edges d.Milliseconds
                | None -> ()
            let app = App.ofDescriptors analysis.Descriptors |> App.withLanguage Language.DotNet |> App.withComponents analysis.Components
            let graphs =
                match analysis.TypeGraph with
                | Some (nodes, edges) -> [ (match app.Meta with Some m -> m.AppName | None -> ""), nodes, edges ]
                | None -> []
            return Ok ([ app ], graphs)
    }

    /// Loads every input and merges them into one system (warnings about conflicts go to stderr).
    let loadApps (options: AnalysisOptions) (currentDirectory: string) (paths: string list) : Task<Result<Loaded, string>> = task {
        let apps = ref []
        let graphs = ref []
        let error = ref None
        for path in paths do
            if error.Value.IsNone then
                match! loadOne options currentDirectory path with
                | Ok (loaded, g) ->
                    apps.Value <- apps.Value @ loaded
                    graphs.Value <- graphs.Value @ g
                | Error e -> error.Value <- Some e
        match error.Value with
        | Some e -> return Error e
        | None ->
            let merged, warnings = Merge.apps apps.Value
            for w in warnings do eprintfn "Warning: %s" w
            return Ok { Apps = merged; TypeGraphs = graphs.Value }
    }
