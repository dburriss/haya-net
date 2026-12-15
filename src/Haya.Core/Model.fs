namespace Haya.Core.Analysis

open Haya.Core

/// Direction of a collaboration relative to the component. Mirrors `Haya.Direction`.
type Direction =
    | Upstream = 1
    | Downstream = 2

/// What a collaboration is, beyond who calls whom (ADR030). Mirrors `Haya.Interaction`. `Unspecified` is an ordinary call and
/// `Direction` says who calls whom; `Publishes` and `Consumes` mark a link to a queue, broker, topic, app or system that
/// carries events. They imply the direction (`Publishes` downstream, `Consumes` upstream) and are what `impact --through-events`
/// follows.
type Interaction = Unspecified = 0 | Publishes = 1 | Consumes = 2

/// The type of relationship between the team and the application or system. Mirrors `Haya.Relationship`.
type Relationship = Owned = 1 | Shared = 2 | Internal = 3 | External = 4

/// What kind of application this is. Used to pick the shape of the app in diagrams. Mirrors `Haya.AppKind`.
type AppKind = Unspecified = 0 | Service = 1 | WebApp = 2 | Api = 3 | Worker = 4 | Database = 5 | Queue = 6 | Person = 7 | Agent = 8 | MobileApp = 9

/// The language/runtime of the analysed codebase. Set by the analyser that produced the app. Mirrors nothing in `Haya`:
/// users never declare it.
type Language = Unknown = 0 | DotNet = 1 | JavaScript = 2

/// Tags (ADR029): free-form labels on an attribute. Both analysers normalise the same way, so the two stacks agree.
module Tags =
    /// A tag is trimmed and lowercased. Empty ones are dropped, duplicates removed and the rest sorted.
    let normalise (tags: string seq) : string list =
        tags
        |> Seq.map (fun t -> (if isNull t then "" else t).Trim().ToLowerInvariant())
        |> Seq.filter (fun t -> t <> "")
        |> Seq.distinct
        |> Seq.sort
        |> Seq.toList

type ResponsibilityDescriptor = {
    Description: string
    ComponentName: string
    ComponentSource: string
    /// The app named by an explicit `App =` on the attribute (ADR027); "" when not given. Only read while the apps of an
    /// analysis are worked out (`Partition`): it is not written to or read from describe files.
    /// Free-form labels of the class (ADR029), normalised by `Tags.normalise`: lowercase, sorted, no duplicates.
    Tags: string list
    App: string
}

/// A class marked `[Important]` (ADR028): a component worth showing, with a short reason.
type ImportantDescriptor = {
    Description: string
    ComponentName: string
    ComponentSource: string
    /// The app named by an explicit `App =` on the attribute; "" when not given. Like `ResponsibilityDescriptor.App` it is
    /// only read while the apps are worked out and is not written to describe files.
    /// Free-form labels of the class (ADR029), normalised by `Tags.normalise`: lowercase, sorted, no duplicates.
    Tags: string list
    App: string
    /// The responsibilities, by their text, this class is important for (matching is trimmed and case-insensitive). Empty when none
    /// are named. Written to describe files only when non-empty (0.16).
    Responsibilities: string list
}

type CollaboratorDescriptor = {
    Direction: Direction
    /// `Publishes` or `Consumes` (ADR030) when the collaboration carries events; `Unspecified` for an ordinary call. The
    /// analysers have already made `Direction` agree with it, so a reader of the model need not.
    Interaction: Interaction
    Tech: string
    Protocol: string
    DataDescription: string
    Description: string
    Name: string
    System: string
    Relationship: Relationship
    ComponentName: string
    ComponentSource: string
    Repository: string
    Owner: string
    /// What the collaborator is. For a user (`User`) the kind of user: `Person`, `Agent` or `MobileApp`.
    Kind: AppKind
    /// True for a user of the app (ADR027, declared with `User`): it has no app or system of its own, so it is named by
    /// `Name` alone, and it is always upstream. A user is not told apart by its `Kind`, since an `Agent` or a `MobileApp`
    /// can also be an app of ours.
    User: bool
    /// The app named by an explicit `App =` on the attribute (ADR027); "" when not given. See `ResponsibilityDescriptor.App`.
    /// Free-form labels of the class (ADR029), normalised by `Tags.normalise`: lowercase, sorted, no duplicates.
    Tags: string list
    App: string
    /// The responsibilities, by their text, this collaboration is about (matching is trimmed and case-insensitive). Empty when none
    /// are named. Written to describe files only when non-empty (0.16).
    Responsibilities: string list
}

type AppDescriptor = {
    Name: string
    Description: string
    System: string
    Repository: string
    Owner: string
    /// The technology the application is built with, e.g. ".NET 10 / ASP.NET Core".
    Tech: string
    Kind: AppKind
    /// Lifecycle stage of the application, e.g. "production" or "experimental". Empty when not given.
    Lifecycle: string
    /// Criticality tier of the application, e.g. "1". Empty when not given.
    Tier: string
    /// Free-form labels of the application (ADR029), normalised by `Tags.normalise`.
    Tags: string list
}

/// What is said about a system as a whole (ADR041): declared with `[System]` / `system()` or in the `systems` section of the
/// configuration. A system is named by its `Name` (case-insensitive); the other fields are empty when not given.
type SystemDescriptor = {
    Name: string
    Description: string
    Owner: string
    /// A full URL once resolved (ADR037); also the repository of an app of the system that names none (ADR041).
    Repository: string
}

type Descriptor =
    | Responsibility of ResponsibilityDescriptor
    | Collaborator of CollaboratorDescriptor
    | Important of ImportantDescriptor
    | AppDecl of AppDescriptor
    | SystemDecl of SystemDescriptor


module Descriptor =
    let collaborators (descriptors: Descriptor list) =
        descriptors |> List.choose (function | Collaborator x -> Some x | _ -> None)
    
    let responsibilities (descriptors: Descriptor list) =
        descriptors |> List.choose (function | Responsibility x -> Some x | _ -> None) 
    
    let importants (descriptors: Descriptor list) =
        descriptors |> List.choose (function | Important x -> Some x | _ -> None)

    let apps (descriptors: Descriptor list) =
        descriptors |> List.choose (function | AppDecl x -> Some x | _ -> None)

    let systems (descriptors: Descriptor list) =
        descriptors |> List.choose (function | SystemDecl x -> Some x | _ -> None)


module SystemDescriptor =
    let private lower (s: string) = s.ToLowerInvariant()

    /// A system that says nothing yet.
    let named (name: string) : SystemDescriptor = { Name = name; Description = ""; Owner = ""; Repository = "" }

    /// The system of that name (case-insensitive), if there is one.
    let tryFind (name: string) (systems: SystemDescriptor list) =
        systems |> List.tryFind (fun s -> lower s.Name = lower name)

    /// The declarations of each system become one, in the order the systems first appear (a declaration without a name is
    /// dropped): per field the first non-empty value wins, and a different non-empty value is a warning (ADR041), as for apps
    /// (`Merge.apps`).
    let merge (declared: SystemDescriptor list) : SystemDescriptor list * string list =
        let one (group: SystemDescriptor list) =
            let head = List.head group
            let pick (field: string) (get: SystemDescriptor -> string) =
                let values = group |> List.map get |> List.filter (fun v -> v <> "") |> List.distinct
                match values with
                | first :: _ :: _ ->
                    let all = values |> List.map (fun v -> "'" + v + "'") |> String.concat " and "
                    first, [ $"Conflicting {field} for system '{head.Name}': {all}; keeping '{first}'" ]
                | [ first ] -> first, []
                | [] -> "", []
            let description, w1 = pick "description" (fun s -> s.Description)
            let owner, w2 = pick "owner" (fun s -> s.Owner)
            let repository, w3 = pick "repository" (fun s -> s.Repository)
            { head with Description = description; Owner = owner; Repository = repository }, w1 @ w2 @ w3
        declared
        |> List.filter (fun s -> s.Name <> "")
        |> List.groupBy (fun s -> lower s.Name)
        |> List.map (snd >> one)
        |> List.unzip
        |> fun (systems, warnings) -> systems, List.concat warnings

    /// `primary` with what it leaves empty filled from `fallback` (ADR041: an attribute, then the configuration), and the
    /// systems only `fallback` has added after them. Neither side is merged here and nothing is reported.
    let fill (primary: SystemDescriptor list) (fallback: SystemDescriptor list) : SystemDescriptor list =
        let orElse (a: string) (b: string) = if a <> "" then a else b
        let filled =
            primary
            |> List.map (fun p ->
                match tryFind p.Name fallback with
                | Some f -> { p with Description = orElse p.Description f.Description; Owner = orElse p.Owner f.Owner; Repository = orElse p.Repository f.Repository }
                | None -> p)
        filled @ (fallback |> List.filter (fun f -> (tryFind f.Name primary).IsNone))

/// A parameter of a constructor or method: its name and the display string of its type, as the language writes it.
type Parameter = { Name: string; Type: string }

/// What a public member of a class is.
type MemberKind = Method = 1 | Property = 2 | Field = 3 | Event = 4

/// A public member declared on a class (not inherited).
type Member = {
    Name: string
    Kind: MemberKind
    /// The display string of the return, property, field or event type, in the language's own short form
    /// (`Task<bool>` in C#, `Promise<boolean>` in TypeScript).
    Type: string
    /// Methods and indexers only: the parameters in order.
    Parameters: Parameter list
}

/// Size and complexity of the code of a type, or of many types added up (ADR038). The analysers only count; the
/// arithmetic on these (roll-ups, averages) is in `Metrics`. `Cc`, `CogC` and `Methods` are sums over the members of the
/// type; `MaxCc` and `MaxCogC` are the worst single member.
type CodeMetrics = {
    /// Physical lines of the declaration, first token to last line.
    Loc: int
    /// Lines of the declaration that hold at least one token (no blank or comment-only lines).
    Lloc: int
    /// Cyclomatic complexity (McCabe), summed over the members.
    Cc: int
    /// Cognitive complexity (SonarSource), summed over the members.
    CogC: int
    /// Members with a body.
    Methods: int
    MaxCc: int
    MaxCogC: int
}

module CodeMetrics =
    let zero : CodeMetrics = { Loc = 0; Lloc = 0; Cc = 0; CogC = 0; Methods = 0; MaxCc = 0; MaxCogC = 0 }

    /// Sums of the sums, the worst of the worst.
    let add (a: CodeMetrics) (b: CodeMetrics) : CodeMetrics =
        { Loc = a.Loc + b.Loc; Lloc = a.Lloc + b.Lloc; Cc = a.Cc + b.Cc; CogC = a.CogC + b.CogC; Methods = a.Methods + b.Methods
          MaxCc = max a.MaxCc b.MaxCc; MaxCogC = max a.MaxCogC b.MaxCogC }

/// Many types' `CodeMetrics` added up (ADR038): an app, a system, or the types nothing reaches. Only raw sums and
/// maxima are kept; every average is derived from them (`Totals`), never an average of averages.
type CodeTotals = {
    /// The sum of the measured types (the maxima: the worst over them).
    Total: CodeMetrics
    /// The types that were measured.
    Types: int
    /// Of those, the annotated ones.
    AnnotatedTypes: int
    /// `Lloc` of the annotated ones.
    AnnotatedLloc: int
}

/// One type of a project shared by several apps (ADR039), kept so a system's total can count it once. Identified by where it is
/// declared (`Source`, `Name`), as a component is: the type graph's `Key` differs between the analysers and is never written out.
type SharedType = {
    Name: string
    /// Relative to the analysed root, as for a component.
    Source: string
    /// An annotated class (it counts in `AnnotatedTypes` and `AnnotatedLloc`).
    Annotated: bool
    Metrics: CodeMetrics
}

/// What a describe file keeps so that totals above the app can be rebuilt without the type graph (ADR039): the part of an
/// app's code that adding the apps up would count twice, and the code no app owns. Only written when the analysed code has
/// projects that belong to no single app.
type SharedCode = {
    /// The totals of the app's types in its own projects: `App.Metrics` without the shared types below.
    Own: CodeTotals
    /// The measured types of the shared projects that the app owns or reaches, by key.
    Types: SharedType list
    /// The measured types of the shared projects that no app of the analysis owns or reaches. Written on every app of the
    /// analysis, so any subset of its apps still says it; a type that an app of another file reaches is placed (see `Totals.unplaced`).
    Unplaced: SharedType list
}

/// Another annotated class of the same app that a class reaches in code (ADR018): directly, or through unannotated types.
type ComponentDependency = {
    /// The class reached.
    Name: string
    Source: string
    /// The names of the unannotated types between, in order along the shortest chain. Empty when direct.
    Via: string list
}

/// The constructors and public members of a class that carries a Haya attribute. Keyed like the descriptors by
/// `ComponentName` and `ComponentSource`. Only collected at `Detail.Members` (ADR017, ADR018).
type ComponentDetail = {
    Name: string
    Source: string
    /// Each public constructor's parameters, in order.
    Constructors: Parameter list list
    Members: Member list
    /// The annotated classes of the same app this class reaches (ADR018), by name then source.
    Dependencies: ComponentDependency list
    /// Size and complexity of the class (ADR038); None when not measured (older describe files, a type from a referenced assembly).
    Metrics: CodeMetrics option
}

module ComponentDetail =
    let private signature (ps: Parameter list) = ps |> List.map (fun p -> p.Name + ": " + p.Type) |> String.concat ", "

    /// The one ordering rule for both analysers: constructors by parameter count then signature; members by kind,
    /// then name, then signature. Ordinal string comparison.
    let normalise (c: ComponentDetail) =
        { c with
            Constructors = c.Constructors |> List.sortBy (fun ps -> List.length ps, signature ps)
            Members = c.Members |> List.sortBy (fun m -> int m.Kind, m.Name, signature m.Parameters + " -> " + m.Type)
            Dependencies = c.Dependencies |> List.sortBy (fun d -> d.Name, d.Source) }

/// One application: what a single describe file (or one analysed solution) holds.
type App = {
    Info: AppDescriptor option
    Responsibilities: ResponsibilityDescriptor list
    Collaborators: CollaboratorDescriptor list
    /// The classes marked `[Important]` (ADR028).
    Importants: ImportantDescriptor list
    /// What the app is written in, as known by the analyser. `Unknown` when the source did not say.
    Language: Language
    /// The constructors and members of the annotated classes. Empty unless analysed (or described) at `Detail.Members`.
    Components: ComponentDetail list
    /// Size and complexity of the app's code, over every analysed type of the app (ADR038); None when not measured.
    Metrics: CodeTotals option
    /// The shared-project part of `Metrics` and the unplaced code (ADR039); None when there are no shared projects, or when not measured.
    Shared: SharedCode option
    /// What is said about systems (ADR041). A system belongs to the analysis, not to one app: an analysis puts all of them on its
    /// first app, and the readers (`Graph`, the catalogs) take the systems of every app, so where they sit does not matter.
    Systems: SystemDescriptor list
}

module App =
    let private emptyInfo = { Name = ""; Description = ""; Owner = ""; System = ""; Repository = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }

    let ofDescriptors (descriptors: Descriptor list) =
        { Info = descriptors |> Descriptor.apps |> List.tryHead
          Responsibilities = descriptors |> Descriptor.responsibilities
          Collaborators = descriptors |> Descriptor.collaborators
          Importants = descriptors |> Descriptor.importants
          Language = Language.Unknown
          Components = []
          Metrics = None
          Shared = None
          Systems = descriptors |> Descriptor.systems }

    /// The same app with the details of its classes, in the shared order (`ComponentDetail.normalise`).
    let withComponents (components: ComponentDetail list) (app: App) =
        { app with Components = components |> List.map ComponentDetail.normalise }

    /// The same app, marked as written in `language`.
    let withLanguage (language: Language) (app: App) = { app with Language = language }

    /// The app's details, or an empty one when it has none.
    let info (app: App) = app.Info |> Option.defaultValue emptyInfo

    /// Where a collaborator that names no system belongs, worked out over all the analysed apps (it needs them, since the
    /// app it names may be in another system than the one that names it). A user never belongs to a system, and an
    /// `External` collaborator goes to "External". Otherwise it is the app of that name (case-insensitive):
    /// - in the owning app's own system, when there is one;
    /// - else the system of the one app of that name elsewhere, so it is that app and not a second one in the owner's system;
    /// - else the owning app's system: an app that is not part of this analysis (another repository) is expected, and is a
    ///   node of the owner's system until its own declaration is merged in (a describe file holds the collaborator as
    ///   written, so this is decided when the apps are put together).
    /// Renderers apply this so that they agree on which system a collaborator is in.
    let resolveSystems (apps: App list) : App list =
        let declared =
            apps |> List.choose (fun a -> a.Info |> Option.filter (fun m -> m.Name <> "") |> Option.map (fun m -> m.Name.ToLowerInvariant(), m.System))
        let systemOf (owner: string) (c: CollaboratorDescriptor) =
            let name = c.Name.ToLowerInvariant()
            let systems = declared |> List.filter (fun (n, _) -> n = name) |> List.map snd |> List.distinct
            match systems with
            | [ only ] when only <> owner -> only
            | _ -> owner
        let fill (owner: string) (c: CollaboratorDescriptor) =
            if c.System <> "" || c.User then c
            elif c.Relationship = Relationship.External then { c with System = "External" }
            else { c with System = systemOf owner c }
        apps
        |> List.map (fun app ->
            let owner = app.Info |> Option.map (_.System) |> Option.defaultValue ""
            { app with Collaborators = app.Collaborators |> List.map (fill owner) })


/// The users of the apps (ADR027): collaborators declared with `User`. Users of the same name, whatever the case and
/// whichever class or app they are declared on, are one user.
module Users =
    let private lower (s: string) = s.ToLowerInvariant()

    /// The declarations of each named user, in the order the names first appear; the declarations of one user in source
    /// order (file, then the order they were declared in).
    let declarations (collaborators: CollaboratorDescriptor list) : (string * CollaboratorDescriptor list) list =
        collaborators
        |> List.filter (fun c -> c.User && c.Name <> "")
        |> List.groupBy (fun c -> lower c.Name)
        |> List.map (fun (key, ds) -> key, ds |> List.sortBy (fun c -> c.ComponentSource))

    /// The distinct non-empty descriptions of one user, each with the source of the first declaration that gives it, in
    /// source order. More than one is a conflict, and the first is the one used.
    let descriptions (declared: CollaboratorDescriptor list) : (string * string) list =
        declared
        |> List.filter (fun c -> c.Description <> "")
        |> List.fold (fun (acc: (string * string) list) c -> if acc |> List.exists (fun (d, _) -> d = c.Description) then acc else acc @ [ c.Description, c.ComponentSource ]) []

    /// One user from its declarations: the first one in source order that has a description (else the first) gives the
    /// kind, relationship and technology, and the owner is the first that is not empty.
    let merge (declared: CollaboratorDescriptor list) : CollaboratorDescriptor =
        let primary = declared |> List.tryFind (fun c -> c.Description <> "") |> Option.defaultWith (fun () -> List.head declared)
        { primary with Owner = declared |> List.map (_.Owner) |> List.tryFind (fun o -> o <> "") |> Option.defaultValue "" }

/// A class that carries `[App]`: the app it declares and where it is.
type AppClass = { AppName: string; ClassName: string; ClassSource: string }

/// An annotated class reaching another annotated class, directly or through types that carry no attribute.
type ClassUse = { FromName: string; FromSource: string; ToName: string; ToSource: string }

/// What one project (C#) or package (TypeScript) holds, as an analyser found it. `Project` is the identity of the
/// project (its assembly name, or the folder of its package): it only groups descriptors and is never written out.
type ProjectContent = {
    Project: string
    Descriptors: Descriptor list
    /// The classes that carry `[App]` (not an assembly's), as (app name, class name, class source). Such a class is a
    /// component of its app even when it carries nothing else (ADR027).
    AppClasses: AppClass list
    /// The annotated classes each annotated class of this project reaches, by name and source, whatever lies between
    /// them. Together with the components' own `Dependencies` it is what a class of no app is placed by (ADR027).
    Uses: ClassUse list
}

/// A problem found while working out which app each class belongs to. An error (`IsError`) stops the command; a warning is
/// reported and the analysis goes on without the thing it names.
/// `Location` is where the problem is written, as `file(line,column)`, or empty when the analyser has none to give.
type Diagnostic = { IsError: bool; Message: string; Location: string }

module Diagnostic =
    /// The message as shown to a person: prefixed with its location when there is one.
    let show (d: Diagnostic) = if d.Location = "" then d.Message else d.Location + ": " + d.Message

module Interaction =
    /// The direction an interaction stands for: `Publishes` is downstream (we send), `Consumes` upstream (it comes to us).
    let implied (i: Interaction) : Direction option =
        match i with
        | Interaction.Publishes -> Some Direction.Downstream
        | Interaction.Consumes -> Some Direction.Upstream
        | _ -> None

    /// The words for an interaction in output: `publishes`, `consumes`, or "" for an ordinary call.
    let name (i: Interaction) =
        match i with
        | Interaction.Publishes -> "publishes"
        | Interaction.Consumes -> "consumes"
        | _ -> ""

    /// The direction of a collaborator: the one its interaction implies, else the one written, else `fallback`. When the
    /// written direction contradicts the interaction `problems` reports it, and the implied one is used.
    let direction (interaction: Interaction) (written: Direction option) (fallback: Direction) : Direction =
        match implied interaction, written with
        | Some d, _ -> d
        | None, Some d -> d
        | None, None -> fallback

    /// What is wrong with the `Interaction` of a collaborator declaration (ADR030): a `Direction` written on the attribute that
    /// contradicts it (`Publishes` with `Upstream`, `Consumes` with `Downstream`). `written` is the direction as written, None
    /// when the attribute does not say. An analyser knows this; the descriptor does not (it holds the resolved direction).
    let problems (c: CollaboratorDescriptor) (written: Direction option) : Diagnostic list =
        let cls = if c.ComponentName = "" then "an [App] class" else c.ComponentName
        let error message = { IsError = true; Message = message; Location = "" }
        match implied c.Interaction, written with
        | Some d, Some w when d <> w ->
            let word (x: Direction) = if x = Direction.Upstream then "upstream" else "downstream"
            [ error $"The collaborator '{c.Name}' on {cls} {name c.Interaction}, which is always {word d}, but its Direction is {word w}; remove Direction" ]
        | _ -> []

/// What a `User` may say (ADR027). An analyser checks the declarations made with `User` (or an attribute derived from it)
/// with this, where it knows which attribute a descriptor came from: a plain `Collaborator` of kind `Person` is also a
/// user, but it may say whatever a collaborator may, so it is not checked.
module UserDeclaration =
    let problems (c: CollaboratorDescriptor) : Diagnostic list =
        let cls = if c.ComponentName = "" then "an [App] class" else c.ComponentName
        let error message = { IsError = true; Message = message; Location = "" }
        [ if c.Name = "" then error $"A user on {cls} has no name"
          if c.System <> "" then error $"The user '{c.Name}' on {cls} names a system; a user has no system, remove System"
          if c.Direction = Direction.Downstream then error $"The user '{c.Name}' on {cls} is downstream; a user is always upstream, remove Direction"
          if c.Interaction <> Interaction.Unspecified then
              error $"The user '{c.Name}' on {cls} {Interaction.name c.Interaction}; a user only calls the app, remove Interaction (Publishes and Consumes are for a collaborator)" ]

/// One app that `Partition.apps` found, and the projects whose code is its own: the projects that declare it, and
/// the projects with no app that join the only app there is. Used to share the type graph out between the apps.
type PartitionedApp = {
    App: App
    Projects: string list
}

/// The apps of an analysed solution or TypeScript project (ADR027).
module Partition =
    let private lower (s: string) = s.ToLowerInvariant()
    let private error (message: string) = { IsError = true; Message = message; Location = "" }
    let private warning (message: string) = { IsError = false; Message = message; Location = "" }

    /// Works out the apps from what each project holds:
    /// - the apps are the `AppDecl`s, on a class or on the assembly of a project; an app is named by its `Name`;
    /// - a class belongs to the app declared in its own project; a project that declares no app joins the one app of
    ///   the solution when there is exactly one (a solution split over a web project and its libraries), and when no app
    ///   is declared at all everything is one app with no details;
    /// - an explicit `App` on a responsibility or collaborator names its app, in this project or another;
    /// - a class that cannot be placed (the project declares several apps and the class names none, or the project has
    ///   no app and the solution has several, or it names an app that does not exist) is a warning and is left out;
    /// - two apps with the same name are an error: the second is ignored.
    /// `components` are the details of the annotated classes; each goes to the app that owns its class, and a class's
    /// dependencies on classes of another app are dropped (a dependency is within one app). Apps come out ordered by name.
    ///
    /// `repository` (ADR037) resolves repositories as the apps are made, so that what is written out holds full URLs: an app with no
    /// repository gets that of its system (ADR041) and else `settings.Default`, and a slug (an app's, a system's or a collaborator's) is
    /// expanded against `settings.BaseUrl`. The default is never given to a collaborator, whose repository is that of another app.
    ///
    /// `configured` is the `systems` of the configuration (ADR041): the declarations found in the code (`SystemDecl`, merged by name)
    /// come first and the configuration fills what they leave empty. A system that no app or collaborator is in is dropped, with a
    /// warning when the code declared it; the configuration is shared by many solutions, so what it says about other systems is
    /// ignored quietly. The result is on the first app.
    let appsWith (repository: RepositorySettings) (configured: SystemDescriptor list) (projects: ProjectContent list) (components: ComponentDetail list) : PartitionedApp list * Diagnostic list =
        let declared =
            [ for p in projects do
                for d in p.Descriptors do
                    match d with
                    | AppDecl a -> yield p.Project, a
                    | _ -> () ]
        // the first declaration of a name is the app; a later one is a duplicate and is not an app
        let diagnostics = ResizeArray<Diagnostic>()
        let unique =
            declared
            |> List.fold (fun (acc: (string * AppDescriptor) list) (project, a) ->
                match (if a.Name = "" then None else acc |> List.tryFind (fun (_, x) -> lower x.Name = lower a.Name)) with
                | Some (first, _) ->
                    let where = if first = project then $"twice in {project}" else $"in {first} and in {project}"
                    diagnostics.Add (error $"The app '{a.Name}' is declared {where}")
                    acc
                | None -> acc @ [ project, a ]) []
        let note (warnings: string list) =
            for w in warnings do
                if not (diagnostics |> Seq.exists (fun d -> d.Message = w)) then diagnostics.Add (warning w)
        // the systems (ADR041): the declarations of the code merged by name, then the configuration for what they leave empty
        let declaredSystems =
            let merged, warnings = projects |> List.collect (fun p -> Descriptor.systems p.Descriptors) |> SystemDescriptor.merge
            note warnings
            merged
        let usedSystems =
            [ for (_, a) in unique -> lower a.System
              for p in projects do
                  for d in p.Descriptors do
                      match d with
                      | Collaborator c when not c.User -> yield lower c.System
                      | _ -> () ]
            |> List.filter (fun s -> s <> "")
            |> Set.ofList
        let isUsed (s: SystemDescriptor) = usedSystems.Contains (lower s.Name)
        for s in declaredSystems do
            if not (isUsed s) then
                note [ $"The system '{s.Name}' is declared, but no app or collaborator is in it; the declaration is ignored" ]
        let systems =
            SystemDescriptor.fill declaredSystems (SystemDescriptor.merge configured |> fst)
            |> List.filter isUsed
            |> List.map (fun s ->
                let r, ws = RepositorySettings.expand repository s.Repository
                note ws
                { s with Repository = r })
        let projectNames = projects |> List.map (_.Project)
        let appsOf (project: string) = unique |> List.filter (fun (p, _) -> p = project)
        // the app a class belongs to when it names none: Some key (project, app name) or None with the reason
        let appKey (project: string, a: AppDescriptor) = project, lower a.Name
        let defaultOf (project: string) : Result<string * string, string> =
            match appsOf project, unique with
            | [ one ], _ -> Ok (appKey one)
            | [], [ only ] -> Ok (appKey only)
            | [], [] -> Ok (project, "")
            | [], several ->
                let names = several |> List.map (fun (_, a) -> $"'{a.Name}'") |> String.concat ", "
                Error $"{project} declares no app and the solution has several ({names}); add App = to name one"
            | several, _ ->
                let names = several |> List.map (fun (_, a) -> $"'{a.Name}'") |> String.concat ", "
                Error $"{project} declares several apps ({names}); add App = to name one"
        let byName (name: string) = unique |> List.tryFind (fun (_, a) -> a.Name <> "" && lower a.Name = lower name)
        // (class name, class source, app key) for each descriptor that found its app, with the descriptors in order
        let place (project: string) (explicit: string) (cls: string) =
            let fallback () = defaultOf project
            if explicit = "" then fallback ()
            else
                match byName explicit with
                | Some found -> Ok (appKey found)
                | None ->
                    diagnostics.Add (warning $"{cls} names the app '{explicit}', which is not declared; it is placed with the app of {project}")
                    fallback ()
        let report (cls: string) (reason: string) =
            let who = if cls = "" then "A user on an [App] class" else cls
            diagnostics.Add (warning $"{who} is left out: {reason}")
        // every descriptor of a class, in source order, with the app its project or its `App` gives it, or why it has none:
        // such a class is held back until the classes of the apps have been walked (below)
        let all =
            [ for p in projects do
                for d in p.Descriptors do
                    match d with
                    | Responsibility r -> yield d, place p.Project r.App r.ComponentName, (r.ComponentName, r.ComponentSource)
                    | Collaborator c -> yield d, place p.Project c.App c.ComponentName, (c.ComponentName, c.ComponentSource)
                    | Important i -> yield d, place p.Project i.App i.ComponentName, (i.ComponentName, i.ComponentSource)
                    | AppDecl _ | SystemDecl _ -> () ]
        // the classes that carry [App], by the app they declare
        let appClasses =
            [ for p in projects do
                for ac in p.AppClasses do
                    match unique |> List.tryFind (fun (project, a) -> project = p.Project && lower a.Name = lower ac.AppName) with
                    | Some found -> yield appKey found, (ac.ClassName, ac.ClassSource)
                    | None -> () ]
        // which annotated class reaches which: what the analysers record per project, and the components' own dependencies
        let reaches =
            let fromProjects = projects |> List.collect (fun p -> p.Uses |> List.map (fun u -> (u.FromName, u.FromSource), (u.ToName, u.ToSource)))
            let fromComponents =
                components |> List.collect (fun c -> c.Dependencies |> List.map (fun d -> (c.Name, c.Source), (d.Name, d.Source)))
            fromProjects @ fromComponents |> List.groupBy fst |> List.map (fun (k, xs) -> k, xs |> List.map snd |> List.distinct) |> Map.ofList
        let everyUser = projects |> List.collect (fun p -> p.Descriptors |> List.choose (function Collaborator c -> Some c | _ -> None))
        for (_, declared) in Users.declarations everyUser do
            match Users.descriptions declared with
            | (first, source1) :: (_, source2) :: _ ->
                let name = (List.head declared).Name
                let at (source: string) = if source = "" then "the [App] class" else source
                let where1, where2 = at source1, at source2
                diagnostics.Add (warning $"The user '{name}' is described differently in {where1} and in {where2}; the description from {where1} ('{first}') is used")
            | _ -> ()
        // the apps: each declared one, or the single app with no details
        let appList : ((string * string) * AppDescriptor option) list =
            match unique with
            | [] -> if projects.IsEmpty then [] else [ (((List.head projectNames), ""), None) ]
            | _ -> unique |> List.map (fun (p, a) -> appKey (p, a), Some a)
        // with no app declared, every project's key is its own: they all fold into the first project's app
        let normalise (key: string * string) =
            match unique with
            | [] -> (match appList with (k, _) :: _ -> k | [] -> key)
            | _ -> key
        // the classes of an app by its own say: those placed in it, and those that carry its [App]
        let rootsOf (key: string * string) =
            Set.ofList
                [ for (_, outcome, ck) in all do
                    match outcome with
                    | Ok k when normalise k = key && fst ck <> "" -> yield ck
                    | _ -> ()
                  for (k, ck) in appClasses do
                    if normalise k = key then yield ck ]
        // a class that names no app, in a project that cannot give it one, belongs to each app whose classes reach it, directly
        // or through others of its own (a walk that stops at a class of another app); cycles are walked once
        let held =
            all |> List.choose (fun (_, outcome, ck) -> match outcome with Error _ when fst ck <> "" -> Some ck | _ -> None) |> Set.ofList
        let reachedBy =
            appList
            |> List.map (fun (key, _) ->
                let roots = rootsOf key
                let seen = ref roots
                let frontier = ref (Set.toList roots)
                while not frontier.Value.IsEmpty do
                    let next =
                        [ for c in frontier.Value do
                            for n in reaches |> Map.tryFind c |> Option.defaultValue [] do
                                if not (seen.Value.Contains n) && held.Contains n then yield n ]
                        |> List.distinct
                    seen.Value <- Set.union seen.Value (Set.ofList next)
                    frontier.Value <- next
                key, Set.intersect seen.Value held)
            |> Map.ofList
        let reachedAtAll = reachedBy |> Map.toList |> List.fold (fun acc (_, s) -> Set.union acc s) Set.empty
        for (d, outcome, ck) in all do
            match outcome with
            | Error why when not (reachedAtAll.Contains ck) ->
                let cls = match d with Responsibility r -> r.ComponentName | Collaborator c -> c.ComponentName | Important i -> i.ComponentName | AppDecl _ | SystemDecl _ -> ""
                report cls why
            | _ -> ()
        let build (key: string * string, info: AppDescriptor option) =
            let reached = reachedBy |> Map.tryFind key |> Option.defaultValue Set.empty
            let mine =
                all
                |> List.filter (fun (_, outcome, ck) -> match outcome with Ok k -> normalise k = key | Error _ -> reached.Contains ck)
                |> List.map (fun (d, _, _) -> d)
            let ownedBy = Set.union (rootsOf key) reached
            let comps =
                components
                |> List.filter (fun c -> ownedBy.Contains (c.Name, c.Source))
                |> List.map (fun c -> { c with Dependencies = c.Dependencies |> List.filter (fun d -> ownedBy.Contains (d.Name, d.Source)) })
            let resolvedInfo =
                info |> Option.map (fun i ->
                    let ofSystem = SystemDescriptor.tryFind i.System systems |> Option.map (_.Repository) |> Option.defaultValue ""
                    let r, ws = RepositorySettings.forApp repository ofSystem i.Repository
                    note ws
                    { i with Repository = r })
            let resolvedCollaborator (c: CollaboratorDescriptor) =
                let r, ws = RepositorySettings.expand repository c.Repository
                note ws
                { c with App = ""; Repository = r }
            let app =
                { Info = resolvedInfo
                  // the explicit `App` has done its work: the descriptor sits in its app now, and is not written out
                  Responsibilities = mine |> List.choose (function Responsibility r -> Some { r with App = "" } | _ -> None)
                  Collaborators = mine |> List.choose (function Collaborator c -> Some (resolvedCollaborator c) | _ -> None)
                  Importants = mine |> List.choose (function Important i -> Some { i with App = "" } | _ -> None)
                  Language = Language.Unknown
                  Components = []
                  Metrics = None
                  Shared = None
                  Systems = [] }
                |> App.withComponents comps
            // the projects whose own app this is: where it is declared, and the projects that join it
            let theirs =
                projectNames
                |> List.filter (fun project -> match defaultOf project with Ok k -> normalise k = key | Error _ -> false)
            { App = app; Projects = theirs }
        let result = appList |> List.map build
        // a responsibility named by text (a collaborator's or an [Important]'s) that no app has: a warning, not an error
        let norm (text: string) = text.Trim().ToLowerInvariant()
        let known = result |> List.collect (fun x -> x.App.Responsibilities |> List.map (fun r -> norm r.Description)) |> Set.ofList
        let named =
            result
            |> List.collect (fun x ->
                (x.App.Collaborators |> List.collect (fun c -> c.Responsibilities |> List.map (fun t -> c.ComponentName, t)))
                @ (x.App.Importants |> List.collect (fun i -> i.Responsibilities |> List.map (fun t -> i.ComponentName, t))))
        for (cls, text) in named do
            if not (known.Contains (norm text)) then
                let message = $"{cls} links to the responsibility '{text}', which no app has"
                if not (diagnostics |> Seq.exists (fun d -> d.Message = message)) then diagnostics.Add (warning message)
        let sorted = result |> List.sortBy (fun x -> match x.App.Info with Some i -> lower i.Name, i.System | None -> "", "")
        // the systems belong to the analysis: they go on its first app
        let withSystems =
            match sorted with
            | first :: rest -> { first with App = { first.App with Systems = systems } } :: rest
            | [] -> []
        withSystems, List.ofSeq diagnostics

    /// `appsWith` with nothing resolved: repositories stay as the analysers found them.
    let apps (projects: ProjectContent list) (components: ComponentDetail list) : PartitionedApp list * Diagnostic list =
        appsWith RepositorySettings.none [] projects components
