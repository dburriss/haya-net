namespace Haya.Tool

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
open System.Threading.Tasks

/// Loading the inputs of a command: describe files and analysed solutions, merged into one set of apps.
module Inputs =

    /// How a solution is analysed beyond its own source: which compiled references to read, whether to report them,
    /// whether to collect the constructors and members of the annotated classes (`Detail.Members`), and whether to
    /// keep the type graph, and whether to measure the size and complexity of the code (`Metrics`, ADR038).
    /// `Phase` receives the label of what is being worked on (`Status.openingLabel`, `Status.analysingLabel`) for a spinner, and
    /// `Warn` each warning line (with its "Warning: " prefix); the defaults ignore phases and print warnings to stderr.
    type AnalysisOptions = { References: Roslyn.ReferenceOptions; Verbose: bool; Members: bool; TypeGraph: bool; Metrics: bool; Repository: RepositorySettings; Systems: SystemDescriptor list; Phase: string -> unit; Warn: string -> unit }

    let analysisOptions (includeReferences: bool) (assemblyGlobs: string list) (verbose: bool) =
        { References = { Include = includeReferences; AssemblyGlobs = assemblyGlobs }; Verbose = verbose; Members = false; TypeGraph = false; Metrics = false; Repository = RepositorySettings.none; Systems = []; Phase = ignore; Warn = fun line -> eprintfn "%s" line }

    /// The options with what the configuration says about repositories (ADR037: a slug is expanded and an app with none gets the default)
    /// and about systems (ADR041: the `systems` section, which an app with no repository of its own takes the repository from).
    let withConfig (cfg: Config.Resolved) (options: AnalysisOptions) =
        { options with Repository = Config.repository cfg; Systems = Config.systems cfg }

    /// The merged apps, and the type graph of each analysed solution, one per app (named as in the app's `App`, or "" when it has
    /// none) and, when projects belong to no single app, a shared one (ADR038). A describe file has no type graph.
    type Loaded = { Apps: App list; TypeGraphs: Index.TypeGraph list }

    /// The apps of one input: a haya describe file (json/yaml) or an analysed solution (one app, or several: ADR027).
    let private loadOne (options: AnalysisOptions) (currentDirectory: string) (path: string) : Task<Result<App list * Index.TypeGraph list, string>> = task {
        if not (IO.fileExists path) then return Error $"Input not found: {path}"
        elif Decode.isDescribeFile path then
            return Decode.apps path (IO.readAllText path) |> Result.map (fun apps -> apps, [])
        else
            options.Phase(Status.openingLabel (System.IO.Path.GetFileName path))
            let! sln = path |> Roslyn.openSolution
            // the metrics are rolled up per app from the annotated classes (`Index.attribute`), so they are found whenever the metrics are asked for;
            // they are dropped again below when the output does not show them (ADR038)
            let depth : Descriptors.AnalysisDepth = { Members = options.Members || options.Metrics; TypeGraph = options.TypeGraph; Metrics = options.Metrics }
            let! analysis = sln |> Descriptors.getAnalysisReporting (fun project -> options.Phase(Status.analysingLabel project)) depth options.References currentDirectory Descriptors.attributeNames
            if options.Verbose then
                for (assembly, typeName) in analysis.Referenced do
                    printfn "Including %s: %s" assembly typeName
                match analysis.Dependencies with
                | Some d -> printfn "Dependencies: %d types, %d edges in %d ms" d.Types d.Edges d.Milliseconds
                | None -> ()
            // ADR027: one analysis can hold several apps. Which app a class belongs to is worked out in Haya.Core.
            let partitioned, partitionDiagnostics = Partition.appsWith options.Repository options.Systems analysis.Projects analysis.Components
            let diagnostics = analysis.Diagnostics @ partitionDiagnostics
            // errors are returned below and reported by the caller; only warnings are printed here
            for d in diagnostics |> List.filter (fun d -> not d.IsError) do
                options.Warn("Warning: " + Diagnostic.show d)
            if diagnostics |> List.exists (_.IsError) then
                return Error (diagnostics |> List.filter (_.IsError) |> List.map Diagnostic.show |> String.concat "\n")
            else
            // the type graph of the solution, shared out by project: a node is in the app of its project (the key starts
            // with the assembly name), so the types of a project that declares no app go with the app they joined. The types of
            // a project that belongs to no single app are the pool: `Index.attribute` gives each app those it owns or reaches
            // and adds up the metrics of every app (ADR038).
            let apps, graphs =
                match analysis.TypeGraph with
                | Some (nodes, edges) ->
                    let belongs (p: PartitionedApp) (n: TypeNode) = p.Projects |> List.exists (fun project -> n.Key.StartsWith (project + "::"))
                    let own : Index.TypeGraph list =
                        [ for p in partitioned do
                            let name = match p.App.Info with Some m -> m.Name | None -> ""
                            let mine = nodes |> List.filter (belongs p)
                            let keys = mine |> List.map (_.Key) |> Set.ofList
                            yield { Index.TypeGraph.App = name; Nodes = mine; Edges = edges |> List.filter (fun e -> keys.Contains e.From) } ]
                    let pool = nodes |> List.filter (fun n -> not (partitioned |> List.exists (fun p -> belongs p n)))
                    Index.attribute partitioned own pool edges
                | None -> partitioned |> List.map (_.App), []
            let apps = if options.Members then apps else apps |> List.map (fun a -> { a with Components = [] })
            return Ok (apps |> List.map (App.withLanguage Language.DotNet), graphs)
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
            for w in warnings do options.Warn("Warning: " + w)
            return Ok { Apps = merged; TypeGraphs = graphs.Value }
    }
