namespace Haya.Roslyn

open System
open System.Collections.Generic
open System.Collections.Immutable
open System.Threading.Tasks
open Microsoft.CodeAnalysis
open Haya
open Haya.Core.Analysis

// `MetaAttribute` is deprecated (ADR027) but still read as an `App` declared on the assembly.
#nowarn "44"

/// Builds Haya descriptors from the Haya attributes found in a C# solution with Roslyn.
module Descriptors =
    let attributeNames = [typeof<ResponsibilityAttribute>.FullName; typeof<CollaboratorAttribute>.FullName; typeof<ImportantAttribute>.FullName; typeof<AppAttribute>.FullName; typeof<MetaAttribute>.FullName; typeof<SystemAttribute>.FullName]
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
    /// A constant as text. One that did not bind (a misspelt enum member) has no value: the callers leave it out and
    /// `attributeProblems` reports it, so it is never read here.
    let private constantToString (c: TypedConstant) = match c.Value with null -> "" | v -> v.ToString()
    /// `file(line,column)` of a location, the file relative to `rootPath`; empty for one that is not in source.
    let locationOf (rootPath: string) (location: Location) =
        if isNull location || not location.IsInSource then "" else
        let span = location.GetLineSpan()
        let file = try makeRelativePath rootPath span.Path with _ -> span.Path
        $"{file}({span.StartLinePosition.Line + 1},{span.StartLinePosition.Character + 1})"
    /// Where an attribute is written.
    let attributeLocation (rootPath: string) (attr: AttributeData) =
        match attr.ApplicationSyntaxReference with
        | null -> ""
        | r -> locationOf rootPath (r.GetSyntax().GetLocation())
    let namedArgumentsToMap (args: ImmutableArray<KeyValuePair<string, TypedConstant>>) =
        args |> Seq.filter (fun x -> x.Value.Kind <> TypedConstantKind.Error) |> Seq.map (fun x -> x.Key, constantToString x.Value) |> Map.ofSeq
    /// An array argument (`Tags`) has no single value: `TypedConstant.Value` throws for it, so it is read apart.
    let private isArray (c: TypedConstant) = c.Kind = TypedConstantKind.Array
    /// The named arguments of an attribute: the defaults baked into a custom attribute with its `*Defaults` marker
    /// (`markerFullName`), overridden by the arguments written at the usage site.
    let namedArguments (markerFullName: string) (attr: AttributeData) =
        let defaults = Roslyn.attributeDefaults markerFullName attr |> List.filter (fun (_, c) -> not (isArray c) && c.Kind <> TypedConstantKind.Error) |> List.map (fun (k, v) -> k, constantToString v) |> Map.ofList
        attr.NamedArguments |> Seq.filter (fun x -> not (isArray x.Value) && x.Value.Kind <> TypedConstantKind.Error) |> Seq.fold (fun m x -> Map.add x.Key (constantToString x.Value) m) defaults
    /// A string-array named argument of an attribute: the usage site's list, else the one baked into a custom attribute
    /// with its `*Defaults` marker (a list written at the usage site replaces the default one).
    let private namedStrings (name: string) (markerFullName: string) (attr: AttributeData) : string list =
        let site = attr.NamedArguments |> Seq.tryFind (fun x -> x.Key = name) |> Option.map (fun x -> x.Value)
        let baked = Roslyn.attributeDefaults markerFullName attr |> List.tryFindBack (fun (k, _) -> k = name) |> Option.map snd
        match (match site with Some _ -> site | None -> baked) with
        | Some c when isArray c -> c.Values |> Seq.map (fun v -> match v.Value with null -> "" | x -> x.ToString()) |> List.ofSeq
        | _ -> []
    /// The `Tags` of an attribute (ADR029): the usage site's, else the defaults baked into a custom attribute. Normalised.
    let namedTags (markerFullName: string) (attr: AttributeData) : string list =
        namedStrings "Tags" markerFullName attr |> Tags.normalise
    /// The `Responsibilities` of an attribute (ADR045): the names of the responsibilities it is linked to, as written.
    let namedResponsibilities (markerFullName: string) (attr: AttributeData) : string list =
        namedStrings "Responsibilities" markerFullName attr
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
                    Tags = namedTags typeof<ResponsibilityDefaultsAttribute>.FullName attr
                    App = map |> Map.tryFind "App" |> Option.defaultValue ""
                }
            ) |> Some
        else
            None
    let (|IsImportant|_|) (rootPath: string) (symbol: ISymbol) =
        let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<ImportantAttribute>.FullName]
        if attrs |> List.isEmpty |> not then
            attrs |> List.map (fun attr ->
                let map = namedArguments typeof<ImportantDefaultsAttribute>.FullName attr
                Important {
                    Description = map |> Map.tryFind "Description" |> Option.defaultValue ""
                    ComponentName = symbol.Name
                    ComponentSource = componentSource rootPath symbol
                    Tags = namedTags typeof<ImportantDefaultsAttribute>.FullName attr
                    App = map |> Map.tryFind "App" |> Option.defaultValue ""
                    Responsibilities = namedResponsibilities typeof<ImportantDefaultsAttribute>.FullName attr
                }
            ) |> Some
        else
            None
    let private parseEnum<'a> (value: string) = Enum.Parse(typeof<'a>, value) :?> 'a
    
    /// A `[User]`, or an attribute derived from it, is a collaborator that is a user (ADR027): upstream, a person unless told
    /// otherwise, and named by its constructor argument or `Name`. On a class that carries `[App]` it attaches to the app
    /// as a whole, so it names no class (and the class is not a component for it). A plain `[Collaborator]` of kind
    /// `Person` is a user too, and says what it likes: it is as a collaborator was before `User` existed.
    /// Each collaborator attribute on the symbol as a descriptor, with whether it was written with `User` (or one derived from it).
    let private readCollaborators (rootPath: string) (symbol: ISymbol) : (bool * Direction option * CollaboratorDescriptor) list =
        let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<CollaboratorAttribute>.FullName]
        let carriesApp =
            not (symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<AppAttribute>.FullName; typeof<MetaAttribute>.FullName] |> List.isEmpty)
        if attrs |> List.isEmpty |> not then
            attrs |> List.map (fun attr ->
                let isUser = Roslyn.isAttributeOf typeof<UserAttribute>.FullName attr
                let map =
                    if isUser then namedArguments typeof<UserDefaultsAttribute>.FullName attr
                    else namedArguments typeof<CollaboratorDefaultsAttribute>.FullName attr
                // the direction as written on the attribute (or baked into a custom one); None when it says nothing
                let written = map |> Map.tryFind "Direction" |> Option.map parseEnum<Direction>
                let interaction = map |> Map.tryFind "Interaction" |> Option.map parseEnum<Interaction> |> Option.defaultValue Interaction.Unspecified
                // an interaction implies the direction (ADR030); a contradicting one is reported by `interactionProblems`
                let direction = Interaction.direction interaction written (if isUser then Direction.Upstream else Direction.Downstream)
                let tech = map |> Map.tryFind "Technology" |> Option.defaultValue "" 
                let protocol = map |> Map.tryFind "Protocol" |> Option.defaultValue "" 
                let dataDescription = map |> Map.tryFind "DataDescription" |> Option.defaultValue ""
                let description = map |> Map.tryFind "Description" |> Option.defaultValue ""
                let ctorName =
                    if isUser && attr.ConstructorArguments.Length > 0 then (match attr.ConstructorArguments.[0].Value with :? string as n -> n | _ -> "")
                    else ""
                let name = if ctorName <> "" then ctorName else map |> Map.tryFind "Name" |> Option.defaultValue ""
                let system = map |> Map.tryFind "System" |> Option.defaultValue ""
                let relationship = map |> Map.tryFind "Relationship" |> Option.map parseEnum<Relationship>|> Option.defaultValue Relationship.Internal
                let repository = map |> Map.tryFind "Repository" |> Option.defaultValue ""
                let owner = map |> Map.tryFind "Owner" |> Option.defaultValue ""
                let kind =
                    map |> Map.tryFind "Kind" |> Option.map parseEnum<AppKind>
                    |> Option.defaultValue (if isUser then AppKind.Person else AppKind.Unspecified)
                let onApp = isUser && carriesApp
                // a user on an [App] class belongs to the app that class declares (its name, when the class declares one)
                let ownApp =
                    if not onApp then ""
                    else
                        symbol.GetAttributes()
                        |> Roslyn.filterAttributes [typeof<AppAttribute>.FullName]
                        |> List.map (fun a -> namedArguments typeof<AppDefaultsAttribute>.FullName a |> Map.tryFind "Name" |> Option.defaultValue "")
                        |> function [ one ] -> one | _ -> ""
                isUser, written, {
                    Direction = direction
                    Interaction = interaction
                    Tech = tech
                    Protocol = protocol 
                    DataDescription = dataDescription
                    Description = description
                    Name = name
                    System = system
                    Relationship = relationship
                    ComponentName = if onApp then "" else symbol.Name
                    ComponentSource = if onApp then "" else componentSource rootPath symbol
                    Repository = repository
                    Owner = owner
                    Kind = kind
                    User = isUser || kind = AppKind.Person
                    Tags = namedTags (if isUser then typeof<UserDefaultsAttribute>.FullName else typeof<CollaboratorDefaultsAttribute>.FullName) attr
                    App = (match map |> Map.tryFind "App" |> Option.defaultValue "" with "" -> ownApp | explicit -> explicit)
                    Responsibilities = namedResponsibilities (if isUser then typeof<UserDefaultsAttribute>.FullName else typeof<CollaboratorDefaultsAttribute>.FullName) attr
                }
            )
        else []
    
    let (|IsCollaborator|_|) (rootPath: string) (symbol: ISymbol) =
        match readCollaborators rootPath symbol with
        | [] -> None
        | xs -> xs |> List.map (fun (_, _, c) -> Collaborator c) |> Some

    /// What is wrong with the declarations made with `User` on the symbol (ADR027). A plain `Collaborator` of kind `Person`
    /// is not checked: it may say what a collaborator may.
    let userProblems (rootPath: string) (symbol: ISymbol) : Diagnostic list =
        // `readCollaborators` keeps the order of the attributes, so they pair up with the descriptors
        let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<CollaboratorAttribute>.FullName]
        List.zip attrs (readCollaborators rootPath symbol)
        |> List.filter (fun (_, (isUser, _, _)) -> isUser)
        |> List.collect (fun (attr, (_, _, c)) ->
            UserDeclaration.problems c |> List.map (fun d -> { d with Location = attributeLocation rootPath attr }))

    /// What is wrong with the `Interaction` of the collaborators (not the users: `userProblems` has those) on the symbol
    /// (ADR030): a `Direction` written that contradicts it. Located at the `Direction` argument when it is written there.
    let interactionProblems (rootPath: string) (symbol: ISymbol) : Diagnostic list =
        let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<CollaboratorAttribute>.FullName]
        List.zip attrs (readCollaborators rootPath symbol)
        |> List.filter (fun (_, (isUser, _, _)) -> not isUser)
        |> List.collect (fun (attr, (_, written, c)) ->
            let at =
                match attr.ApplicationSyntaxReference with
                | null -> attributeLocation rootPath attr
                | r ->
                    match r.GetSyntax() with
                    | :? Microsoft.CodeAnalysis.CSharp.Syntax.AttributeSyntax as a when not (isNull a.ArgumentList) ->
                        a.ArgumentList.Arguments
                        |> Seq.tryFind (fun x -> not (isNull x.NameEquals) && x.NameEquals.Name.Identifier.Text = "Direction")
                        |> Option.map (fun x -> locationOf rootPath (x.GetLocation()))
                        |> Option.defaultWith (fun () -> attributeLocation rootPath attr)
                    | _ -> attributeLocation rootPath attr
            Interaction.problems c written |> List.map (fun d -> { d with Location = at }))

    /// What is wrong with how a Haya attribute on the symbol is written: a property it does not have (`Important(Reason = ...)`)
    /// or a value that does not exist (`AppKind.Web`). Roslyn does not fail on these and Haya does not read compiler
    /// errors, so they are found here and named with the attribute, the argument and where it is written.
    let attributeProblems (rootPath: string) (symbol: ISymbol) : Diagnostic list =
        let rec hasMember (t: INamedTypeSymbol) (name: string) =
            not (isNull t) && (t.GetMembers name |> Seq.exists (fun m -> m.Kind = SymbolKind.Property || m.Kind = SymbolKind.Field) || hasMember t.BaseType name)
        symbol.GetAttributes()
        |> Roslyn.filterAttributes attributeNames
        |> List.collect (fun attr ->
            let attrName = attr.AttributeClass.Name.Replace("Attribute", "")
            let syntaxArgs =
                match attr.ApplicationSyntaxReference with
                | null -> []
                | r ->
                    match r.GetSyntax() with
                    | :? Microsoft.CodeAnalysis.CSharp.Syntax.AttributeSyntax as a when not (isNull a.ArgumentList) ->
                        a.ArgumentList.Arguments |> Seq.toList
                    | _ -> []
            let located (node: SyntaxNode) message =
                { IsError = true; Message = message; Location = locationOf rootPath (node.GetLocation()) }
            let fallback message = { IsError = true; Message = message; Location = attributeLocation rootPath attr }
            let textOf (name: string) =
                syntaxArgs |> List.tryFind (fun a -> not (isNull a.NameEquals) && a.NameEquals.Name.Identifier.Text = name)
            [ for a in syntaxArgs do
                if not (isNull a.NameEquals) then
                    let name = a.NameEquals.Name.Identifier.Text
                    if not (hasMember attr.AttributeClass name) then
                        yield located a $"[{attrName}] has no property '{name}'"
              for kv in attr.NamedArguments do
                if kv.Value.Kind = TypedConstantKind.Error then
                    match textOf kv.Key with
                    | Some a -> yield located a $"[{attrName}] property '{kv.Key}' has a value that does not exist: {a.Expression.ToString().Trim()}"
                    | None -> yield fallback $"[{attrName}] property '{kv.Key}' has a value that does not exist"
              for c in attr.ConstructorArguments do
                if c.Kind = TypedConstantKind.Error then
                    yield fallback $"[{attrName}] has a constructor argument that does not exist" ])

    /// An `[App]` or the deprecated `[Meta]` (and attributes derived from them) on an assembly or on a class (ADR027).
    /// `Meta` spells the name `AppName`; both give the same `AppDecl`.
    let (|IsApp|_|) (symbol: ISymbol) =
        if symbol.Kind = SymbolKind.Assembly || symbol.Kind = SymbolKind.NamedType then
            let attributes = symbol.GetAttributes()
            let fromApp = attributes |> Roslyn.filterAttributes [typeof<AppAttribute>.FullName] |> List.map (fun attr -> "Name", namedArguments typeof<AppDefaultsAttribute>.FullName attr, namedTags typeof<AppDefaultsAttribute>.FullName attr)
            let fromMeta = attributes |> Roslyn.filterAttributes [typeof<MetaAttribute>.FullName] |> List.map (fun attr -> "AppName", namedArguments typeof<MetaDefaultsAttribute>.FullName attr, [])
            match fromApp @ fromMeta with
            | [] -> None // no attributes
            | declared ->
                declared |> List.map (fun (nameKey, map, tags) ->
                    let get key = map |> Map.tryFind key |> Option.defaultValue ""
                    AppDecl {
                        Name = get nameKey
                        Description = get "Description"
                        System = get "System"
                        Repository = get "Repository"
                        Owner = get "Owner"
                        Tech = get "Technology"
                        Kind = map |> Map.tryFind "Kind" |> Option.map parseEnum<AppKind> |> Option.defaultValue AppKind.Unspecified
                        Lifecycle = get "Lifecycle"
                        Tier = get "Tier"
                        Tags = tags
                    }
                ) |> Some
        else None // neither an assembly nor a class

    /// A `[System]` (ADR041) on an assembly or on a class, named by its constructor argument or `Name`. A system is told by its
    /// name alone, so one with none is reported by `systemProblems`.
    let (|IsSystem|_|) (rootPath: string) (symbol: ISymbol) =
        if symbol.Kind = SymbolKind.Assembly || symbol.Kind = SymbolKind.NamedType then
            let attrs = symbol.GetAttributes() |> Roslyn.filterAttributes [typeof<SystemAttribute>.FullName]
            if attrs |> List.isEmpty then None
            else
                attrs |> List.map (fun attr ->
                    let named = attr.NamedArguments |> Seq.filter (fun x -> not (isArray x.Value) && x.Value.Kind <> TypedConstantKind.Error) |> Seq.map (fun x -> x.Key, constantToString x.Value) |> Map.ofSeq
                    let get key = named |> Map.tryFind key |> Option.defaultValue ""
                    let ctorName = if attr.ConstructorArguments.Length > 0 then (match attr.ConstructorArguments.[0].Value with :? string as n -> n | _ -> "") else ""
                    SystemDecl {
                        Name = if get "Name" <> "" then get "Name" else ctorName
                        Description = get "Description"
                        Owner = get "Owner"
                        Repository = get "Repository"
                    }) |> Some
        else None

    /// What is wrong with a `[System]` on the symbol: it names no system.
    let systemProblems (rootPath: string) (symbol: ISymbol) : Diagnostic list =
        match symbol with
        | IsSystem rootPath declared ->
            declared
            |> List.choose (function
                | SystemDecl s when s.Name = "" ->
                    let where = if symbol.Kind = SymbolKind.Assembly then $"the assembly {symbol.Name}" else symbol.Name
                    Some { IsError = true; Message = $"A [System] on {where} has no name; write [System(\"Name\")]"; Location = "" }
                | _ -> None)
        | _ -> []

    let mapDescriptors (rootPath: string) (symbol: ISymbol) =
        // A symbol may carry several Haya attributes (e.g. Responsibility and Collaborator): collect all of them.
        [ match symbol with IsResponsibility rootPath xs -> yield! xs | _ -> ()
          match symbol with IsCollaborator rootPath xs -> yield! xs | _ -> ()
          match symbol with IsImportant rootPath xs -> yield! xs | _ -> ()
          match symbol with IsApp xs -> yield! xs | _ -> ()
          match symbol with IsSystem rootPath xs -> yield! xs | _ -> () ]
    
    /// Descriptors of an analysed solution, and the compiled-reference types they were partly built from
    /// (assembly name, type name), so a caller can report them.
    /// `Components` holds the constructors and public members of the annotated classes, only when asked for.
    /// `Dependencies`: with members, the size of the type graph and the time spent building and walking it (ADR018).
    type Analysis =
        { Descriptors: Descriptor list
          /// The same descriptors by project (the assembly name), in the order they were found: what `Partition.apps` works
          /// the apps out from (ADR027). Types from compiled references are a project of their own, named by their assembly.
          Projects: ProjectContent list
          Components: ComponentDetail list
          Referenced: (string * string) list
          /// What is wrong with the declarations made with `User` (ADR027), for the caller to report.
          Diagnostics: Diagnostic list
          Dependencies: {| Types: int; Edges: int; Milliseconds: int64 |} option
          /// The type graph (every class and interface declared in the source), when it was built: at `Members` or `TypeGraph`.
          TypeGraph: (TypeNode list * TypeEdge list) option }

    /// How much to collect beyond the descriptors. `Members`: each annotated class's constructors, public members and
    /// dependencies (and so the type graph). `TypeGraph`: the type graph on its own, without the component details.
    /// `Metrics`: size and complexity of every type (ADR038), syntactically: the type graph is walked without its edges unless another
    /// switch needs them.
    type AnalysisDepth = { Members: bool; TypeGraph: bool; Metrics: bool }

    /// The class carries a `[Responsibility]`, `[Important]`, `[Collaborator]` (so a `[User]`) or `[App]` (an assembly's `[App]` is not a
    /// class). A class with only `[App]` is a component of its app (ADR027).
    let private isAnnotatedClass (symbol: ISymbol) =
        match symbol with
        | :? INamedTypeSymbol as t ->
            not (t.GetAttributes() |> Roslyn.filterAttributes [ typeof<ResponsibilityAttribute>.FullName; typeof<CollaboratorAttribute>.FullName; typeof<ImportantAttribute>.FullName; typeof<AppAttribute>.FullName; typeof<MetaAttribute>.FullName ] |> List.isEmpty)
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

    /// Analyse the solution, calling `report` with the name of each C# project as it is walked (progress for a spinner; may
    /// repeat a name, one walk per search). With `depth.Members`, also collect each annotated class's constructors and public members
    /// (`Detail.Members`) and their dependencies; with `depth.TypeGraph` build the type graph; with neither, no extra work is done.
    let getAnalysisReporting (report: string -> unit) (depth: AnalysisDepth) (references: Roslyn.ReferenceOptions) (rootPath: string) (attributeNames: string list) (solution: Solution) =
        task {
            // One search after the other, never at the same time: the searches walk the same classes of one compilation and
            // ask each for its attributes, and run concurrently on a cold process one of them could be handed a symbol's
            // attributes before they were bound (a default `ImmutableArray`, which throws when enumerated).
            let! classes = attributeNames |> sequentially (fun n -> Roslyn.findClassesWithAttributeReporting report n solution)
            let! meta = attributeNames |> sequentially (fun n -> Roslyn.findAllAssembliesWithAttribute n solution)
            let! referenced = attributeNames |> sequentially (fun n -> Roslyn.findReferencedTypesWithAttribute n references solution)
            // the project a symbol is in: the assembly name (an assembly symbol is its own)
            let projectOf (s: ISymbol) =
                match s with
                | :? IAssemblySymbol as a -> a.Name
                | _ -> s.ContainingAssembly.Name
            // Roslyn hands back the classes of a project in the order the file system listed its files, which differs between
            // machines. Within a project they are put in the order of the source: file path, then position in the file. This is
            // the order the TypeScript analyser reads a package in, so both list an app's classes alike. The projects keep the
            // order they were first found in.
            let inSourceOrder (symbols: ISymbol list) =
                let key (s: ISymbol) =
                    let start = s.Locations |> Seq.tryFind (fun l -> l.IsInSource) |> Option.map (fun l -> l.SourceSpan.Start) |> Option.defaultValue 0
                    componentSource rootPath s, start
                symbols |> List.groupBy projectOf |> List.collect (fun (_, group) -> group |> List.sortBy key)
            let toDescriptors (symbols: ISymbol list seq) =
                // the same symbol is found once per attribute name searched: map each only once
                symbols |> Seq.concat |> Seq.distinctBy (fun s -> s.ToDisplayString(), s.Kind) |> Seq.toList
                |> inSourceOrder
                |> List.collect (fun s -> mapDescriptors rootPath s |> List.map (fun d -> projectOf s, d))
            let referencedTypes =
                referenced |> Seq.concat |> Seq.distinctBy (fun (a, t) -> a.Name, t.ToDisplayString()) |> Seq.toList
            // Only the responsibilities and collaborators of the types: an `App` of a package (on its assembly or a class)
            // describes another app, so it is never read.
            let fromReferences =
                referencedTypes
                |> List.collect (fun (a, t) ->
                    mapDescriptors rootPath t
                    |> List.filter (function AppDecl _ | SystemDecl _ -> false | _ -> true)
                    |> List.map (fun d -> a.Name, d))
            let found = toDescriptors classes @ fromReferences @ toDescriptors meta
            // with several apps, a class that names none is placed by what reaches it (ADR027), so the dependencies are walked
            // whatever the depth; they are only kept in the result when `depth.Members` asked for them
            let severalApps = (found |> List.filter (fun (_, d) -> match d with AppDecl _ -> true | _ -> false) |> List.length) > 1
            let needEdges = depth.Members || depth.TypeGraph || severalApps
            let walk = needEdges || depth.Metrics
            let annotated =
                (classes |> Seq.concat |> Seq.toList) @ (referencedTypes |> List.map (fun (_, t) -> t :> ISymbol))
                |> List.distinctBy (fun s -> s.ToDisplayString(), s.Kind)
                |> List.filter isAnnotatedClass
                // the classes are found one attribute after the other: put them in the order of the source, as the TypeScript analyser does
                |> inSourceOrder
            let components =
                if not (depth.Members || severalApps) then [] else
                annotated
                |> List.map (fun s ->
                    if depth.Members then
                        let detail = Roslyn.componentDetail (fun t -> isAnnotatedClass t) s.Name (componentSource rootPath s) (s :?> INamedTypeSymbol)
                        // the metrics are written only when asked for (ADR038): `describe --detail members` is as it was without them
                        if depth.Metrics then detail else { detail with Metrics = None }
                    else { Name = s.Name; Source = componentSource rootPath s; Constructors = []; Members = []; Dependencies = []; Metrics = None })
            // ADR018: the annotated classes each class reaches, walked over every type declared in the source
            let! components, stats, graph =
                if not walk then Task.FromResult (components, None, None) else
                task {
                    let watch = Diagnostics.Stopwatch.StartNew()
                    let! nodes, edges = Roslyn.typeGraphReporting report depth.Metrics needEdges (fun t -> isAnnotatedClass t) (componentSource rootPath) solution
                    let result = if components.IsEmpty then components else Dependencies.attach nodes edges components
                    let stats = if depth.Members then Some {| Types = nodes.Length; Edges = edges.Length; Milliseconds = watch.ElapsedMilliseconds |} else None
                    let graph = if depth.Members || depth.TypeGraph || depth.Metrics then Some (nodes, edges) else None
                    return result, stats, graph
                }
            // what each annotated class reaches, for the project it is in
            let projectOfClass = annotated |> List.map (fun s -> (s.Name, componentSource rootPath s), projectOf s) |> Map.ofList
            let usesOf (project: string) =
                components
                |> List.filter (fun c -> projectOfClass |> Map.tryFind (c.Name, c.Source) = Some project)
                |> List.collect (fun c -> c.Dependencies |> List.map (fun d -> { FromName = c.Name; FromSource = c.Source; ToName = d.Name; ToSource = d.Source }))
            // the classes that carry [App]; an assembly's [App] is not one
            let appClassesOf (project: string) =
                [ for s in annotated do
                    if s.Kind = SymbolKind.NamedType && projectOf s = project then
                        for d in mapDescriptors rootPath s do
                            match d with
                            | AppDecl a -> yield { AppName = a.Name; ClassName = s.Name; ClassSource = componentSource rootPath s }
                            | _ -> () ]
            let components = if depth.Members then components else []
            let userDiagnostics =
                (Seq.concat classes |> Seq.toList) @ (Seq.concat meta |> Seq.toList) @ (referencedTypes |> List.map (fun (_, t) -> t :> ISymbol))
                |> List.distinctBy (fun s -> s.ToDisplayString(), s.Kind)
                |> List.collect (fun s -> attributeProblems rootPath s @ userProblems rootPath s @ interactionProblems rootPath s @ systemProblems rootPath s)
            let projects =
                found
                |> List.map fst
                |> List.distinct
                |> List.map (fun project ->
                    { Project = project
                      Descriptors = found |> List.filter (fun (p, _) -> p = project) |> List.map snd
                      AppClasses = appClassesOf project
                      Uses = usesOf project })
            return { Descriptors = found |> List.map snd
                     Projects = projects
                     Components = components
                     Referenced = referencedTypes |> List.map (fun (a, t) -> a.Name, t.ToDisplayString())
                     Diagnostics = userDiagnostics
                     Dependencies = stats
                     TypeGraph = graph }
        }

    /// `getAnalysisReporting` with no progress callback.
    let getAnalysisWithOptions (depth: AnalysisDepth) (references: Roslyn.ReferenceOptions) (rootPath: string) (attributeNames: string list) (solution: Solution) =
        getAnalysisReporting ignore depth references rootPath attributeNames solution

    let getAnalysisWith (references: Roslyn.ReferenceOptions) (rootPath: string) (attributeNames: string list) (solution: Solution) =
        getAnalysisWithOptions { Members = false; TypeGraph = false; Metrics = false } references rootPath attributeNames solution

    let getDescriptorsWith (references: Roslyn.ReferenceOptions) (rootPath: string) (attributeNames: string list) (solution: Solution) =
        task {
            let! analysis = getAnalysisWith references rootPath attributeNames solution
            return analysis.Descriptors
        }

    let getDescriptors (rootPath: string) (attributeNames: string list) (solution: Solution) =
        getDescriptorsWith Roslyn.ReferenceOptions.none rootPath attributeNames solution
