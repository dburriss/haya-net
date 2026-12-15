namespace Haya.Core

open Haya.Core.Analysis

/// A resolved graph of systems, apps and the relationships between them. Language-neutral and renderer-neutral:
/// the interactive HTML explorer is built from it. The resolution rules are those of the C4 container diagram
/// (`Diagram.sprintMermaidC4L2`): own systems are boundaries around their apps, other systems are single nodes.
module Graph =

    type NodeKind =
        /// A system that holds our apps (drawn as a boundary), or another system known only from collaborators.
        | System = 1
        /// An app with its own `[Meta]`, or one declared from a collaborator inside one of our systems.
        | App = 2
        /// A user of our apps (ADR027): a person, an AI agent or a mobile app (`Node.AppKind`). Known only from `User`
        /// declarations: no app, no system, no `[App]`.
        | User = 3

    /// A dependency of a class on another class of its app (ADR018): its id, and the unannotated types in between.
    type ComponentLink = { Id: string; Via: string list }

    /// A class of an app that carries a `[Responsibility]`, `[Collaborator]` or `[Important]`: its name and the source it was found in
    /// (relative to the analysed root; `Assembly::Namespace.Type` for a type from a referenced assembly).
    type Component =
        { /// The app id, `__`, then the class name; a second class of the same name in the app gets `_2`, and so on.
          Id: string
          Name: string
          Source: string
          /// The descriptions of the class's responsibilities, in the order they were found.
          Responsibilities: string list
          /// The descriptions of the class's `[Important]` (ADR028): at most one, as a list for the document.
          Important: string list
          /// The texts of the responsibilities the class's `[Important]` names (it is important for them), as written.
          NoteworthyFor: string list
          /// The tags of the class (ADR029): those of all its attributes, normalised.
          Tags: string list
          /// `Detail.Members` only: each public constructor's parameters.
          Constructors: Parameter list list
          /// `Detail.Members` only: the public members declared on the class.
          Members: Member list
          /// `Detail.Members` only: the other classes of the same app this class reaches in code, by name then source.
          Uses: ComponentLink list
          /// `Detail.Members` only: the ids of the classes of the same app that depend on this one, in component order.
          UsedBy: string list
          /// Size and complexity of the class (ADR038), when it was measured (`Detail.Members` and the `Metrics` switch).
          Metrics: CodeMetrics option }

    type Node =
        { Id: string
          Kind: NodeKind
          Name: string
          /// The id of the system node this app is in. `None` for systems, and for apps without a system.
          Parent: string option
          /// Systems only: true when the system holds apps of ours (a boundary), false for another system.
          OwnSystem: bool
          /// Apps: true when the node has its own `[Meta]`; false when it is known only from a collaborator.
          HasMeta: bool
          AppKind: AppKind
          Relationship: Relationship
          Description: string
          Tech: string
          Owner: string
          Repository: string
          Tier: string
          Lifecycle: string
          /// The tags of the app (ADR029): those of its `[App]`. Empty for the other kinds of node.
          Tags: string list
          Responsibilities: string list
          /// Apps with a `Meta` only: each class that carries a responsibility or collaborator, once, by name then source.
          Components: Component list
          /// Apps: size and complexity over every analysed type of the app (ADR038), when measured. Systems: the types of their apps,
          /// each counted once (`Totals.ofApps`, ADR039).
          Metrics: CodeTotals option }

    type Edge =
        { From: string
          To: string
          Direction: Direction
          /// `Publishes` or `Consumes` (ADR030) when the collaboration carries events. Such an edge always runs from the app
          /// that declares it to the node it publishes to or consumes from, whatever its `Direction`: the app depends on the
          /// broker either way. `Unspecified` for an ordinary call.
          Interaction: Interaction
          Protocol: string
          Label: string
          /// The ids of the classes at the `From` end: the class the collaborator is on, or, at the far end of one, the
          /// classes of that app that name this one back. Empty when the end is the node as a whole.
          FromComponents: string list
          /// The ids of the classes at the `To` end, as `FromComponents`.
          ToComponents: string list
          /// The texts of the responsibilities the collaborator(s) behind this edge name, as written, without duplicates.
          Responsibilities: string list
          /// For each class (by id) at either end of the edge, the texts of the responsibilities named by that class's own
          /// collaborator(s) on this edge, without duplicates. A class with none named is left out.
          ComponentResponsibilities: (string * string list) list }

    /// `Unplaced`: the code of shared projects that no app owns or reaches (ADR038, ADR039), when measured.
    type Graph = { Nodes: Node list; Edges: Edge list; Unplaced: CodeTotals option }

    let private emptyNode =
        { Id = ""; Kind = NodeKind.App; Name = ""; Parent = None; OwnSystem = false; HasMeta = false
          AppKind = AppKind.Unspecified; Relationship = Relationship.Owned
          Description = ""; Tech = ""; Owner = ""; Repository = ""; Tier = ""; Lifecycle = ""; Tags = []; Responsibilities = []
          Components = []; Metrics = None }

    let private appId (system: string) (appName: string) = Naming.mermaidId (Naming.createName system appName)
    let private systemId (system: string) = Naming.mermaidId system
    let private sameKey (system: string) (appName: string) = String.toLower system + "/" + String.toLower appName

    /// Resolve each class's dependencies (by name and source) to the ids of the other components of its app, and fill
    /// `UsedBy` as their inverse. A dependency on a class that is not a component of the app is dropped.
    let private linkDependencies (details: ComponentDetail list) (components: Component list) =
        let idOf name source = components |> List.tryFind (fun x -> x.Name = name && x.Source = source) |> Option.map (_.Id)
        let linked =
            components
            |> List.map (fun c ->
                let deps =
                    details
                    |> List.tryFind (fun d -> d.Name = c.Name && d.Source = c.Source)
                    |> Option.map (_.Dependencies)
                    |> Option.defaultValue []
                { c with
                    Uses =
                        deps
                        |> List.choose (fun d -> idOf d.Name d.Source |> Option.filter (fun id -> id <> c.Id) |> Option.map (fun id -> { Id = id; Via = d.Via }))
                        |> List.distinctBy (_.Id) })
        linked
        |> List.map (fun c ->
            { c with UsedBy = linked |> List.filter (fun x -> x.Uses |> List.exists (fun l -> l.Id = c.Id)) |> List.map (_.Id) })

    /// Resolve the apps into nodes and edges. Output is ordered by id (nodes) and by first appearance (edges) so it is deterministic.
    /// The classes of the apps (`Node.Components`, `Edge.FromComponents`/`ToComponents`) are only filled from `Detail.Components`,
    /// and their constructors, members and dependencies only at `Detail.Members`.
    let ofApps (detail: Detail) (apps: App list) : Graph =
        let apps = App.resolveSystems apps
        // apps without a meta (or app name) have no identity, so they cannot be a node
        let ownApps =
            apps
            |> List.choose (fun a -> a.Info |> Option.filter (fun m -> m.Name <> "") |> Option.map (fun m -> m, a))
        let ownSystems = ownApps |> List.map (fun (m, _) -> m.System) |> List.distinct
        let ownKeys = ownApps |> List.map (fun (m, _) -> sameKey m.System m.Name)

        // collaborators in one of our systems (or without any system) that name an app
        let isOwnSystem (c: CollaboratorDescriptor) =
            not c.User && c.Name <> "" && (c.System = "" || List.contains c.System ownSystems)
        let collaborators = ownApps |> List.collect (fun (_, a) -> a.Collaborators)
        // Several collaborators can name the same app or system, each saying a little. The first one of source order
        // stands for them, and what it leaves unsaid is filled from the next that says it, as for users.
        let mergeCollaborators (declared: CollaboratorDescriptor list) : CollaboratorDescriptor =
            let first (get: CollaboratorDescriptor -> string) = declared |> List.map get |> List.tryFind (fun v -> v <> "") |> Option.defaultValue ""
            { declared.Head with
                Description = first (_.Description)
                Tech = first (_.Tech)
                Owner = first (_.Owner)
                Repository = first (_.Repository)
                Kind = declared |> List.map (_.Kind) |> List.tryFind (fun k -> k <> AppKind.Unspecified) |> Option.defaultValue AppKind.Unspecified }
        let mergedBy (key: CollaboratorDescriptor -> string) (cs: CollaboratorDescriptor list) =
            cs |> List.groupBy key |> List.map (snd >> mergeCollaborators)
        let declaredHere =
            collaborators
            |> List.filter isOwnSystem
            |> List.filter (fun c -> not (List.contains (sameKey c.System c.Name) ownKeys))
            |> mergedBy (fun c -> sameKey c.System c.Name)
        let otherSystems =
            collaborators
            |> List.filter (fun c -> not c.User && c.System <> "" && not (List.contains c.System ownSystems))
            |> mergedBy (_.System)
        // a user is known by name alone; one without a name cannot be drawn. Declarations of one name, whatever the case
        // and wherever they are, are one user (ADR027): its description is the first one in source order.
        let users =
            Users.declarations collaborators
            |> List.map (fun (_, declared) -> Users.merge declared)

        // one entry per class, however many attributes it carries; a descriptor without a class name is not one
        let componentsOf ((m: AppDescriptor), (a: App)) =
            if not (Detail.atLeast Detail.Components detail) then [] else
            let detailOf (name: string) (source: string) =
                if Detail.atLeast Detail.Members detail then
                    a.Components |> List.tryFind (fun d -> d.Name = name && d.Source = source)
                else None
            (a.Responsibilities |> List.map (fun r -> r.ComponentName, r.ComponentSource))
            @ (a.Collaborators |> List.map (fun c -> c.ComponentName, c.ComponentSource))
            @ (a.Importants |> List.map (fun i -> i.ComponentName, i.ComponentSource))
            |> List.filter (fun (name, _) -> name <> "")
            |> List.distinct
            |> List.sort
            |> List.mapi (fun i (name, source) -> i, (name, source))
            |> fun all ->
                all
                |> List.map (fun (i, (name, source)) ->
                    let before = all |> List.filter (fun (j, (n, _)) -> j < i && n = name) |> List.length
                    let id = appId m.System m.Name + "__" + Naming.mermaidId name
                    { Id = (if before = 0 then id else $"{id}_{before + 1}")
                      Name = name
                      Source = source
                      Responsibilities =
                          a.Responsibilities
                          |> List.filter (fun r -> r.ComponentName = name && r.ComponentSource = source)
                          |> List.map (_.Description)
                      Important =
                          a.Importants
                          |> List.filter (fun i -> i.ComponentName = name && i.ComponentSource = source && i.Description <> "")
                          |> List.map (_.Description)
                      NoteworthyFor =
                          a.Importants
                          |> List.filter (fun i -> i.ComponentName = name && i.ComponentSource = source)
                          |> List.collect (_.Responsibilities)
                          |> List.distinct
                      Tags =
                          (a.Responsibilities |> List.filter (fun r -> r.ComponentName = name && r.ComponentSource = source) |> List.collect (_.Tags))
                          @ (a.Collaborators |> List.filter (fun c -> c.ComponentName = name && c.ComponentSource = source) |> List.collect (_.Tags))
                          @ (a.Importants |> List.filter (fun i -> i.ComponentName = name && i.ComponentSource = source) |> List.collect (_.Tags))
                          |> Tags.normalise
                      Constructors = detailOf name source |> Option.map (_.Constructors) |> Option.defaultValue []
                      Members = detailOf name source |> Option.map (_.Members) |> Option.defaultValue []
                      Uses = []
                      UsedBy = []
                      Metrics = detailOf name source |> Option.bind (_.Metrics) })
                |> fun cs -> if Detail.atLeast Detail.Members detail then linkDependencies a.Components cs else cs

        let parentOf (system: string) = if system = "" then None else Some (systemId system)

        let appNodes =
            ownApps
            |> List.map (fun (m, a) ->
                { emptyNode with
                    Id = appId m.System m.Name
                    Name = m.Name
                    Parent = parentOf m.System
                    HasMeta = true
                    AppKind = m.Kind
                    Description = m.Description
                    Tech = m.Tech
                    Owner = m.Owner
                    Repository = m.Repository
                    Tier = m.Tier
                    Lifecycle = m.Lifecycle
                    Tags = m.Tags
                    Responsibilities = a.Responsibilities |> List.map (_.Description)
                    Components = componentsOf (m, a)
                    Metrics = a.Metrics })
        let declaredNodes =
            declaredHere
            |> List.map (fun c ->
                { emptyNode with
                    Id = appId c.System c.Name
                    Name = c.Name
                    Parent = parentOf c.System
                    AppKind = c.Kind
                    Relationship = c.Relationship
                    Description = c.Description
                    Tech = c.Tech
                    Owner = c.Owner
                    Repository = c.Repository })

        // what is said about a system as a whole (ADR041); the declaration says it first, a collaborator fills what is left
        let declaredSystems = apps |> List.collect (_.Systems) |> SystemDescriptor.merge |> fst
        let declaration (system: string) = SystemDescriptor.tryFind system declaredSystems |> Option.defaultValue (SystemDescriptor.named system)
        let orElse (declared: string) (said: string) = if declared <> "" then declared else said

        let ownSystemNodes =
            (ownSystems @ (declaredHere |> List.map (_.System)))
            |> List.distinct
            |> List.filter (fun s -> s <> "")
            |> List.map (fun s ->
                let mine = ownApps |> List.filter (fun (m, _) -> m.System = s) |> List.map snd
                let d = declaration s
                { emptyNode with
                    Id = systemId s; Kind = NodeKind.System; Name = s; OwnSystem = true
                    Description = d.Description; Owner = d.Owner; Repository = d.Repository
                    Metrics = Totals.ofApps mine })
        let otherSystemNodes =
            otherSystems
            |> List.map (fun c ->
                let d = declaration c.System
                { emptyNode with
                    Id = systemId c.System
                    Kind = NodeKind.System
                    Name = c.System
                    Relationship = c.Relationship
                    Description = orElse d.Description c.Description
                    Owner = orElse d.Owner c.Owner
                    Repository = orElse d.Repository c.Repository })

        let userNodes =
            users
            |> List.map (fun c ->
                { emptyNode with
                    Id = Naming.userId c.Name
                    Kind = NodeKind.User
                    Name = c.Name
                    AppKind = c.Kind
                    Relationship = c.Relationship
                    Description = c.Description
                    Owner = c.Owner })

        // the id a collaborator resolves to, if it is a node at all
        let targetOf (c: CollaboratorDescriptor) =
            if c.User then (if c.Name <> "" then Some (Naming.userId c.Name) else None)
            elif isOwnSystem c then Some (appId c.System c.Name)
            elif c.System <> "" then Some (systemId c.System)
            else None

        // the classes of an app that a collaborator is on, by app id
        let componentsById = ownApps |> List.map (fun (m, a) -> appId m.System m.Name, componentsOf (m, a))
        let classesOf (app: string) (c: CollaboratorDescriptor) =
            componentsById
            |> List.tryFind (fun (id, _) -> id = app)
            |> Option.bind (fun (_, cs) -> cs |> List.tryFind (fun x -> x.Name = c.ComponentName && x.Source = c.ComponentSource))
            |> Option.map (_.Id)
            |> Option.toList
        // every collaborator of an own app, resolved: (app id, collaborator, target id)
        let resolved =
            ownApps
            |> List.collect (fun (m, a) ->
                let self = appId m.System m.Name
                a.Collaborators
                |> List.choose (fun c -> targetOf c |> Option.filter (fun target -> target <> self) |> Option.map (fun target -> self, c, target)))
        // the classes of `app` whose collaborators name `other`
        let namingBack (app: string) (other: string) =
            resolved
            |> List.filter (fun (self, _, target) -> self = app && target = other)
            |> List.collect (fun (self, c, _) -> classesOf self c |> List.map (fun id -> id, c.Responsibilities))
        let edges =
            resolved
            |> List.map (fun (self, c, target) ->
                let mine = classesOf self c
                let theirsWith = namingBack target self
                let theirs = theirsWith |> List.map fst |> List.distinct
                // an upstream collaborator calls us, so the edge runs from it to us; but a consumer of events depends on
                // what it consumes from, so its edge runs from us to the broker like a publisher's (ADR030)
                let flipped = c.Direction = Direction.Upstream && c.Interaction = Interaction.Unspecified
                let edge =
                    if flipped then
                        { From = target; To = self; Direction = c.Direction; Interaction = c.Interaction; Protocol = c.Protocol; Label = c.DataDescription
                          FromComponents = []; ToComponents = []; Responsibilities = []; ComponentResponsibilities = [] }
                    else
                        { From = self; To = target; Direction = c.Direction; Interaction = c.Interaction; Protocol = c.Protocol; Label = c.DataDescription
                          FromComponents = []; ToComponents = []; Responsibilities = []; ComponentResponsibilities = [] }
                let fromClasses, toClasses = if flipped then theirs, mine else mine, theirs
                let perClass = (mine |> List.map (fun id -> id, c.Responsibilities)) @ theirsWith
                edge, (fromClasses, toClasses, c.Responsibilities, perClass))
            // one edge per app pair, direction, protocol and label, as before; the classes of all its collaborators together
            |> fun all ->
                all
                |> List.map fst
                |> List.distinct
                |> List.map (fun edge -> edge, all |> List.filter (fun (e, _) -> e = edge))
            |> List.map (fun (edge, xs) ->
                { edge with
                    FromComponents = xs |> List.collect (fun (_, (f, _, _, _)) -> f) |> List.distinct
                    ToComponents = xs |> List.collect (fun (_, (_, t, _, _)) -> t) |> List.distinct
                    Responsibilities = xs |> List.collect (fun (_, (_, _, rs, _)) -> rs) |> List.distinct
                    ComponentResponsibilities =
                        xs
                        |> List.collect (fun (_, (_, _, _, pc)) -> pc)
                        |> List.groupBy fst
                        |> List.map (fun (id, pairs) -> id, pairs |> List.collect snd |> List.distinct)
                        |> List.filter (fun (_, rs) -> not rs.IsEmpty) })

        let nodes =
            ownSystemNodes @ otherSystemNodes @ userNodes @ appNodes @ declaredNodes
            // a node with its own meta wins over the same id declared from a collaborator
            |> List.distinctBy (_.Id)
            |> List.sortBy (_.Id)
        { Nodes = nodes; Edges = edges; Unplaced = Totals.unplaced apps }
