namespace Haya.Roslyn

open System
open System.Collections.Generic
open System.Collections.Immutable
open System.Threading.Tasks
open Microsoft.CodeAnalysis
open Haya
open Haya.Core.Analysis

/// Builds Haya descriptors from the Haya attributes found in a C# solution with Roslyn.
module Descriptors =
    let attributeNames = [typeof<ResponsibilityAttribute>.FullName; typeof<CollaboratorAttribute>.FullName; typeof<MetaAttribute>.FullName]
    let makeRelativePath (baseDir: string) (targetPath: string) =
        let baseUri = Uri(baseDir.TrimEnd('/') + "/")
        let targetUri = Uri(targetPath)
        baseUri.MakeRelativeUri(targetUri).ToString()
    /// Where a component lives: its source file relative to `rootPath`, or `Assembly::Namespace.Type` for a type
    /// from a compiled reference (no source file).
    let componentSource (rootPath: string) (symbol: ISymbol) =
        match symbol.Locations |> Seq.tryFind (fun l -> l.IsInSource && not (isNull l.SourceTree)) with
        | Some l -> makeRelativePath rootPath l.SourceTree.FilePath
        | None -> $"{symbol.ContainingAssembly.Name}::{symbol.ToDisplayString()}"
    let namedArgumentsToMap (args: ImmutableArray<KeyValuePair<string, TypedConstant>>) =
        args |> Seq.map (fun x -> x.Key, x.Value.Value.ToString()) |> Map.ofSeq
    let private constantToString (c: TypedConstant) = c.Value.ToString()
    /// The named arguments of an attribute: the defaults baked into a custom attribute with its `*Defaults` marker
    /// (`markerFullName`), overridden by the arguments written at the usage site.
    let namedArguments (markerFullName: string) (attr: AttributeData) =
        let defaults = Roslyn.attributeDefaults markerFullName attr |> List.map (fun (k, v) -> k, constantToString v) |> Map.ofList
        attr.NamedArguments |> Seq.fold (fun m x -> Map.add x.Key (constantToString x.Value) m) defaults
    let (|IsResponsibility|_|) (rootPath: string) (symbol: ISymbol) =
        let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<ResponsibilityAttribute>.FullName]
        if attrs |> List.isEmpty |> not then
            attrs |> List.map (fun attr ->
                let map = namedArguments typeof<ResponsibilityDefaultsAttribute>.FullName attr
                let description = map |> Map.tryFind "Description" |> Option.defaultValue ""
                Responsibility {
                    Description = description
                    ComponentName = symbol.Name
                    ComponentSource = componentSource rootPath symbol
                }
            ) |> Some
        else
            None
    let private parseEnum<'a> (value: string) = Enum.Parse(typeof<'a>, value) :?> 'a
    
    let (|IsCollaborator|_|) (rootPath: string) (symbol: ISymbol) =
        let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<CollaboratorAttribute>.FullName]
        if attrs |> List.isEmpty |> not then
            attrs |> List.map (fun attr ->
                let map = namedArguments typeof<CollaboratorDefaultsAttribute>.FullName attr
                let direction = map |> Map.tryFind "Direction" |> Option.map parseEnum<Direction> |> Option.defaultValue Direction.Downstream
                let tech = map |> Map.tryFind "Technology" |> Option.defaultValue "" 
                let protocol = map |> Map.tryFind "Protocol" |> Option.defaultValue "" 
                let dataDescription = map |> Map.tryFind "DataDescription" |> Option.defaultValue ""
                let description = map |> Map.tryFind "Description" |> Option.defaultValue ""
                let appName = map |> Map.tryFind "AppName" |> Option.defaultValue ""
                let system = map |> Map.tryFind "System" |> Option.defaultValue ""
                let relationship = map |> Map.tryFind "Relationship" |> Option.map parseEnum<Relationship>|> Option.defaultValue Relationship.Internal
                let repository = map |> Map.tryFind "Repository" |> Option.defaultValue ""
                let owner = map |> Map.tryFind "Owner" |> Option.defaultValue ""
                let kind = map |> Map.tryFind "Kind" |> Option.map parseEnum<AppKind> |> Option.defaultValue AppKind.Unspecified
                Collaborator {
                    Direction = direction
                    Tech = tech
                    Protocol = protocol 
                    DataDescription = dataDescription
                    Description = description
                    AppName = appName
                    System = system
                    Relationship = relationship
                    ComponentName = symbol.Name
                    ComponentSource = componentSource rootPath symbol
                    Repository = repository
                    Owner = owner
                    Kind = kind
                }
            ) |> Some
        else
            None
    
    let (|IsMeta|_|) (symbol: ISymbol) =
        if symbol.Kind = SymbolKind.Assembly then
            let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<MetaAttribute>.FullName]
            // printfn "Meta Attrs %A" attrs
            if attrs |> List.isEmpty |> not then
                attrs |> List.map (fun attr ->
                    let map = namedArguments typeof<MetaDefaultsAttribute>.FullName attr
                    let appName = map |> Map.tryFind "AppName" |> Option.defaultValue ""
                    let description = map |> Map.tryFind "Description" |> Option.defaultValue ""
                    let owner = map |> Map.tryFind "Owner" |> Option.defaultValue ""
                    let system = map |> Map.tryFind "System" |> Option.defaultValue ""
                    let repository = map |> Map.tryFind "Repository" |> Option.defaultValue ""
                    let tech = map |> Map.tryFind "Technology" |> Option.defaultValue ""
                    let kind = map |> Map.tryFind "Kind" |> Option.map parseEnum<AppKind> |> Option.defaultValue AppKind.Unspecified
                    let lifecycle = map |> Map.tryFind "Lifecycle" |> Option.defaultValue ""
                    let tier = map |> Map.tryFind "Tier" |> Option.defaultValue ""
                    Meta {
                        AppName = appName
                        Description = description
                        System = system
                        Repository = repository
                        Owner = owner
                        Tech = tech
                        Kind = kind
                        Lifecycle = lifecycle
                        Tier = tier
                    }
                ) |> Some
            else None // no attributes
        else None // not an assembly
    
    let mapDescriptors (rootPath: string) (symbol: ISymbol) =
        // A symbol may carry several Haya attributes (e.g. Responsibility and Collaborator): collect all of them.
        [ match symbol with IsResponsibility rootPath xs -> yield! xs | _ -> ()
          match symbol with IsCollaborator rootPath xs -> yield! xs | _ -> ()
          match symbol with IsMeta xs -> yield! xs | _ -> () ]
    
    /// Descriptors of an analysed solution, and the compiled-reference types they were partly built from
    /// (assembly name, type name), so a caller can report them.
    /// `Components` holds the constructors and public members of the annotated classes, only when asked for.
    /// `Dependencies`: with members, the size of the type graph and the time spent building and walking it (ADR018).
    type Analysis =
        { Descriptors: Descriptor list
          Components: ComponentDetail list
          Referenced: (string * string) list
          Dependencies: {| Types: int; Edges: int; Milliseconds: int64 |} option
          /// The type graph (every class and interface declared in the source), when it was built: at `Members` or `TypeGraph`.
          TypeGraph: (TypeNode list * TypeEdge list) option }

    /// How much to collect beyond the descriptors. `Members`: each annotated class's constructors, public members and
    /// dependencies (and so the type graph). `TypeGraph`: the type graph on its own, without the component details.
    type AnalysisDepth = { Members: bool; TypeGraph: bool }

    /// The class carries a `[Responsibility]` or `[Collaborator]` (an assembly's `[Meta]` is not a class).
    let private isAnnotatedClass (symbol: ISymbol) =
        match symbol with
        | :? INamedTypeSymbol as t ->
            not (t.GetAttributes() |> Roslyn.filterAttributes [ typeof<ResponsibilityAttribute>.FullName; typeof<CollaboratorAttribute>.FullName ] |> List.isEmpty)
        | _ -> false

    /// Runs `f` for each name in turn and collects the results in order (unlike `Task.WhenAll`, never two at once).
    let private sequentially (f: string -> Task<'a>) (names: string list) : Task<'a list> =
        task {
            let results = ResizeArray<'a>()
            for name in names do
                let! result = f name
                results.Add result
            return List.ofSeq results
        }

    /// Analyse the solution. With `depth.Members`, also collect each annotated class's constructors and public members
    /// (`Detail.Members`) and their dependencies; with `depth.TypeGraph` build the type graph; with neither, no extra work is done.
    let getAnalysisWithOptions (depth: AnalysisDepth) (references: Roslyn.ReferenceOptions) (rootPath: string) (attributeNames: string list) (solution: Solution) =
        task {
            // One search after the other, never at the same time: the searches walk the same classes of one compilation and
            // ask each for its attributes, and run concurrently on a cold process one of them could be handed a symbol's
            // attributes before they were bound (a default `ImmutableArray`, which throws when enumerated).
            let! classes = attributeNames |> sequentially (fun n -> Roslyn.findClassesWithAttribute n solution)
            let! meta = attributeNames |> sequentially (fun n -> Roslyn.findAllAssembliesWithAttribute n solution)
            let! referenced = attributeNames |> sequentially (fun n -> Roslyn.findReferencedTypesWithAttribute n references solution)
            let toDescriptors (symbols: ISymbol list seq) =
                // the same symbol is found once per attribute name searched: map each only once
                symbols |> Seq.concat |> Seq.distinctBy (fun s -> s.ToDisplayString(), s.Kind) |> Seq.toList |> List.collect (mapDescriptors rootPath)
            let referencedTypes =
                referenced |> Seq.concat |> Seq.distinctBy (fun (a, t) -> a.Name, t.ToDisplayString()) |> Seq.toList
            // Only the types: an assembly-level Meta of a package describes another app, so it is never read.
            let fromReferences = referencedTypes |> List.collect (fun (_, t) -> mapDescriptors rootPath t)
            let components =
                if not depth.Members then [] else
                (classes |> Seq.concat |> Seq.toList) @ (referencedTypes |> List.map (fun (_, t) -> t :> ISymbol))
                |> List.distinctBy (fun s -> s.ToDisplayString(), s.Kind)
                |> List.filter isAnnotatedClass
                |> List.map (fun s -> Roslyn.componentDetail s.Name (componentSource rootPath s) (s :?> INamedTypeSymbol))
            // ADR018: the annotated classes each class reaches, walked over every type declared in the source
            let! components, stats, graph =
                if not (depth.Members || depth.TypeGraph) then Task.FromResult (components, None, None) else
                task {
                    let watch = Diagnostics.Stopwatch.StartNew()
                    let! nodes, edges = Roslyn.typeGraph (fun t -> isAnnotatedClass t) (componentSource rootPath) solution
                    if depth.Members then
                        let result = Dependencies.attach nodes edges components
                        return result, Some {| Types = nodes.Length; Edges = edges.Length; Milliseconds = watch.ElapsedMilliseconds |}, Some (nodes, edges)
                    else
                        return components, None, Some (nodes, edges)
                }
            return { Descriptors = toDescriptors classes @ fromReferences @ toDescriptors meta
                     Components = components
                     Referenced = referencedTypes |> List.map (fun (a, t) -> a.Name, t.ToDisplayString())
                     Dependencies = stats
                     TypeGraph = graph }
        }

    let getAnalysisWith (references: Roslyn.ReferenceOptions) (rootPath: string) (attributeNames: string list) (solution: Solution) =
        getAnalysisWithOptions { Members = false; TypeGraph = false } references rootPath attributeNames solution

    let getDescriptorsWith (references: Roslyn.ReferenceOptions) (rootPath: string) (attributeNames: string list) (solution: Solution) =
        task {
            let! analysis = getAnalysisWith references rootPath attributeNames solution
            return analysis.Descriptors
        }

    let getDescriptors (rootPath: string) (attributeNames: string list) (solution: Solution) =
        getDescriptorsWith Roslyn.ReferenceOptions.none rootPath attributeNames solution
