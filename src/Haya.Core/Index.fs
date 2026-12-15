namespace Haya.Core

open Flexi.Json
open Haya.Core.Analysis

/// A searchable, traversable index over the resolved `Graph.Graph` plus the type graph (every class and interface of
/// the analysed source): entities (systems, apps, users, types), the links between them and traversal queries
/// (`neighbours`, `links`, `impactWith`). Name resolution is in `Resolve`, the verbs' results in `Query`, rendering in `QueryText`. Built on `Graph.ofApps`; nothing about ids, default systems,
/// components or collaborator resolution is re-derived here. Free of reflection so it compiles under Fable.
module Index =

    /// Version of the persisted index document. 0.3 added `Important` to an entity (ADR028). 0.4 followed the describe document's
    /// `interaction` of a collaborator (ADR030): an older cache has no interactions, so it is rebuilt rather than read.
    /// 0.5 added the code metrics of types and apps and the `shared` type graph (ADR038). 0.6 followed describe 0.14 (ADR039): the shared
    /// types and the unplaced code are in the described apps, so the type graphs are only the apps' own, with no `poolKeys` or `shared` one.
    /// 0.7 followed describe 0.15 (ADR041): the described systems (description, owner, repository) are in the index.
    /// 0.8 gave a class's link to a collaborator the direction of the class itself (ADR043), so an older cache is rebuilt.
    /// 0.9 followed describe 0.16: a collaborator and an `[Important]` name the responsibilities (by text) they are about, so a
    /// `Collaborates` link and an important class carry them; an older cache is rebuilt.
    [<Literal>]
    let Version = "0.9"

    module internal Text =
        open System

        /// `PaymentGatewayClient` -> `["payment"; "gateway"; "client"]`. Also splits on `.`, `_` and any other
        /// non-alphanumeric; an acronym stays together (`HTTPClient` -> `http client`).
        let words (s: string) : string list =
            let out = ResizeArray<string>()
            let mutable cur = ""
            let flush () =
                if cur <> "" then out.Add (cur.ToLowerInvariant())
                cur <- ""
            for i in 0 .. s.Length - 1 do
                let c = s[i]
                if not (Char.IsLetterOrDigit c) then flush ()
                else
                    if cur <> "" then
                        let prev = s[i - 1]
                        let lowerToUpper = Char.IsUpper c && (Char.IsLower prev || Char.IsDigit prev)
                        let acronymEnd = Char.IsUpper c && Char.IsUpper prev && i + 1 < s.Length && Char.IsLower s[i + 1]
                        if lowerToUpper || acronymEnd then flush ()
                    cur <- cur + string c
            flush ()
            List.ofSeq out

        let spaced (s: string) = words s |> String.concat " "

        /// One line, at most `n` characters.
        let short (n: int) (s: string) =
            let one = s.Replace("\r", " ").Replace("\n", " ").Trim()
            if one.Length <= n then one else one.Substring(0, n - 1) + "…"

    // ------------------------------------------------------------------------------------------ types

    type EntityKind =
        | System
        | App
        | User
        | Type

    module EntityKind =
        let name (k: EntityKind) =
            match k with
            | System -> "system"
            | App -> "app"
            | User -> "user"
            | Type -> "type"

        let tryParse (s: string) =
            match s.Trim().ToLowerInvariant() with
            | "system" -> Some System
            | "app" -> Some App
            | "user" -> Some User
            | "type" -> Some Type
            | _ -> None

    type LinkKind =
        | Contains
        | References
        | Inherits
        | Uses
        | Collaborates

    module LinkKind =
        let name (k: LinkKind) =
            match k with
            | Contains -> "contains"
            | References -> "references"
            | Inherits -> "inherits"
            | Uses -> "uses"
            | Collaborates -> "collaborates"

        let rank (k: LinkKind) =
            match k with
            | Contains -> 0
            | References -> 1
            | Inherits -> 2
            | Uses -> 3
            | Collaborates -> 4

        let tryParse (s: string) =
            match s.Trim().ToLowerInvariant() with
            | "contains" -> Some Contains
            | "references" -> Some References
            | "inherits" -> Some Inherits
            | "uses" -> Some Uses
            | "collaborates" -> Some Collaborates
            | _ -> None

    /// The type graph of one analysed app (`App` is the app's name from its `App`, "" when it has none).
    type TypeGraph =
        { App: string
          Nodes: TypeNode list
          Edges: TypeEdge list }

    type Entity =
        { /// `sys:<node id>`, `app:<node id>`, `user:<node id>` or `t:<FQN>` (`~2`, `~3` on a duplicate).
          Id: string
          Kind: EntityKind
          Name: string
          /// The namespace-qualified name of a type; the name otherwise.
          FullName: string
          /// A type that carries a `[Responsibility]` or `[Collaborator]` (a component of its app).
          Annotated: bool
          /// A type that carries an `[Important]` (ADR028).
          Important: bool
          /// An app's own description, else the first responsibility, else the important description, else the
          /// description; "" when none.
          Summary: string
          Responsibilities: string list
          /// A type with an `[Important]`: the texts of the responsibilities it is important for, as written. Empty when none.
          NoteworthyFor: string list
          Owner: string
          /// The name of the system the entity is in (a system: its own name).
          System: string
          /// The display name of the app the entity is in (an app: its own name).
          App: string
          Repository: string
          /// Where a type is, relative to the analysed root; "" when unknown.
          Source: string
          /// 1-based line of a type's declaration; 0 when unknown.
          Line: int
          /// The tags of the entity (ADR029): an app's `[App]` tags, a type's tags over all its attributes. Normalised.
          Tags: string list
          /// Annotated types at `Detail.Members` only.
          Members: Member list
          Constructors: Parameter list list
          /// Size and complexity of a type (ADR038); None when not measured. Annotated types only.
          Metrics: CodeMetrics option
          /// Size and complexity of an app or a system over its analysed types (ADR038); None when not measured.
          Totals: CodeTotals option
          /// Apps only.
          Tech: string
          AppKind: string
          Tier: string
          Lifecycle: string }

    type Link =
        { From: string
          To: string
          Kind: LinkKind
          /// `Collaborates`: the data description. "" otherwise.
          Label: string
          /// `Uses`: the unannotated types in between.
          Via: string list
          /// `Collaborates`: "upstream" or "downstream". "" otherwise.
          Direction: string
          /// `Collaborates`: "publishes" or "consumes" when the collaboration carries events (ADR030); "" for an ordinary call.
          /// Such a link always runs from the app that declares it to the node it publishes to or consumes from.
          Interaction: string
          Protocol: string
          /// `Collaborates`: the texts of the responsibilities the collaborator behind this link names, as written. On a link
          /// of a class, those of that class's own collaborator(s); on an app-level link, of the collaborator(s) that made it.
          Responsibilities: string list }

    type Index =
        { Entities: Entity list
          Links: Link list
          ById: Map<string, Entity>
          Outgoing: Map<string, Link list>
          Incoming: Map<string, Link list>
          /// The types of projects shared by several apps that no app reaches (ADR038); None when there are none measured.
          Unplaced: CodeTotals option }

    /// Which way a query follows links.
    type Way =
        | Out
        | In
        | Both

    module Way =
        let tryParse (s: string) =
            match s.Trim().ToLowerInvariant() with
            | "out" -> Some Out
            | "in" -> Some In
            | "both" -> Some Both
            | _ -> None

    /// A node of the `neighbours` tree: reached from its parent by `Link`, followed `Way` (`Out`: the link leaves the
    /// parent; `In`: it arrives at the parent).
    type Branch = { Link: Link; Way: Way; Entity: Entity; Children: Branch list }

    type Tree = { Root: Entity; Branches: Branch list }

    /// The links of one entity at depth 1, each with the entity at the other end.
    type LinkSummary = { Out: (Link * Entity) list; In: (Link * Entity) list }

    /// The blast radius of an entity: the apps that depend on it, directly or transitively, with the hop each is first reached
    /// at, and the owning teams.
    type Affected =
        { Entity: Entity
          Hop: int
          /// The entity at the previous hop (or a root) this app depends on, or, for an event consumer, the publisher.
          Needs: Entity
          /// The collaborates link connecting this app to `Needs`; for an event consumer, its `consumes` link to `Queue`.
          Link: Link
          /// The node the events went through (`ThroughEvents`): what `Needs` publishes to and this app consumes from, whether
          /// a queue, a broker app, a system or any app. None for a direct dependency. It is never itself listed as affected.
          Queue: Entity option }

    /// A user (a person, agent or mobile app) of the root or of an affected app, so who feels the outage.
    type AffectedUser =
        { User: Entity
          /// The root or affected app the user uses.
          Uses: Entity }

    type Impact =
        { Root: Entity
          Affected: Affected list
          Teams: (string * string list) list
          /// The users of the root or of any affected app, once each (ADR023). Not counted in `Affected` or `Teams`.
          Users: AffectedUser list
          /// `ThroughEvents` only: the collaborations with an app of kind `Queue` that say neither `Publishes` nor `Consumes`
          /// (ADR030). The event walk cannot follow them, so the caller says so. 0 when events were not asked for.
          UnmarkedQueueLinks: int }

    // ------------------------------------------------------------------------------------------ building

    let private emptyEntity : Entity =
        { Id = ""; Kind = Type; Name = ""; FullName = ""; Annotated = false; Important = false; Summary = ""; Responsibilities = []; NoteworthyFor = []
          Owner = ""; System = ""; App = ""; Repository = ""; Source = ""; Line = 0; Tags = []; Members = []; Constructors = []; Metrics = None; Totals = None
          Tech = ""; AppKind = ""; Tier = ""; Lifecycle = "" }

    let private emptyLink : Link =
        { From = ""; To = ""; Kind = Contains; Label = ""; Via = []; Direction = ""; Interaction = ""; Protocol = ""; Responsibilities = [] }

    let private appKindName (k: AppKind) = Encode.appKind k

    let private directionName (d: Direction) =
        match d with
        | Direction.Upstream -> "upstream"
        | _ -> "downstream"

    /// The qualified name in a type graph key (`Assembly::global::Ns.Outer.Type`), without the assembly and `global::`.
    /// A key with no `::` (TypeScript: `path:pos`) has no qualified name: the type's own name is used.
    let private qualifiedName (key: string) (name: string) =
        if not (key.Contains "::") then name
        else
            let afterAssembly = key.Substring(key.IndexOf "::" + 2)
            let stripped = if afterAssembly.StartsWith "global::" then afterAssembly.Substring 8 else afterAssembly
            if stripped = "" then name else stripped

    let private nodeEntityId (n: Graph.Node) =
        match n.Kind with
        | Graph.NodeKind.System -> "sys:" + n.Id
        | Graph.NodeKind.User -> "user:" + n.Id
        | _ -> "app:" + n.Id

    let private sortLinks (links: Link list) =
        links
        |> List.distinct
        |> List.sortBy (fun l -> l.From, l.To, LinkKind.rank l.Kind, l.Label, String.concat "\u0001" l.Via, l.Protocol, l.Direction, l.Interaction)

    /// Assemble an index from entities and links (sorted, with the lookups filled).
    let private assemble (entities: Entity list) (links: Link list) : Index =
        let entities = entities |> List.sortBy (_.Id)
        let links = sortLinks links
        let group (key: Link -> string) =
            links |> List.groupBy key |> Map.ofList
        { Entities = entities
          Links = links
          ById = entities |> List.map (fun e -> e.Id, e) |> Map.ofList
          Outgoing = group (_.From)
          Incoming = group (_.To)
          Unplaced = None }

    /// A type to become an entity: from the type graph, the components of the app, or both.
    type private Candidate =
        { AppNode: Graph.Node option
          AppName: string
          Node: TypeNode option
          Comp: Graph.Component option
          BaseId: string
          FullName: string
          Name: string
          Source: string
          Line: int
          /// Unique within `AppName`: the type graph key, or the component id.
          Key: string }

    /// Build the index of a resolved graph (at `Detail.Members` for the classes' members and dependencies) and the type
    /// graphs of its apps.
    let ofGraph (graph: Graph.Graph) (typeGraphs: TypeGraph list) : Index =
        let nodeById = graph.Nodes |> List.map (fun n -> n.Id, n) |> Map.ofList
        let appNodes = graph.Nodes |> List.filter (fun n -> n.Kind = Graph.NodeKind.App)
        let entityGraphs = typeGraphs
        let findApp (name: string) =
            if name = "" then None
            else
                match appNodes |> List.tryFind (fun n -> n.Name = name) with
                | Some n -> Some n
                | None -> appNodes |> List.tryFind (fun n -> n.Name.ToLowerInvariant() = name.ToLowerInvariant())
        let systemOf (n: Graph.Node) =
            n.Parent |> Option.bind (fun p -> Map.tryFind p nodeById) |> Option.map (_.Name) |> Option.defaultValue ""
        let summaryOf (resps: string list) (important: string list) (description: string) =
            match resps, important with
            | r :: _, _ -> r
            | [], i :: _ -> i
            | [], [] -> description

        // ---- the type entities: one candidate per type node; the components with no type node join them
        let typeCandidates =
            entityGraphs
            |> List.collect (fun tg ->
                let appNode = findApp tg.App
                tg.Nodes
                |> List.distinctBy (_.Key)
                |> List.map (fun n ->
                    let fqn = qualifiedName n.Key n.Name
                    { AppNode = appNode; AppName = tg.App; Node = Some n; Comp = None
                      BaseId = "t:" + fqn; FullName = fqn; Name = n.Name; Source = n.Source; Line = n.Line; Key = n.Key }))
            |> List.sortBy (fun c -> c.BaseId, c.Source, c.Line, c.AppName, c.Key)

        // an annotated class is one entity: its component is the one of its app with the same name and source
        let claimedAfter, matched =
            typeCandidates
            |> List.fold (fun (claimed: Set<string>, acc) c ->
                    let comp =
                        match c.AppNode with
                        | Some a ->
                            a.Components
                            |> List.tryFind (fun x -> x.Name = c.Name && x.Source = c.Source && not (claimed.Contains x.Id))
                        | None -> None
                    let claimed = match comp with Some x -> claimed.Add x.Id | None -> claimed
                    claimed, { c with Comp = comp } :: acc) ((Set.empty: Set<string>), [])
        let matched = List.rev matched
        let componentOnly =
            appNodes
            |> List.collect (fun a ->
                a.Components
                |> List.filter (fun x -> not (claimedAfter.Contains x.Id))
                |> List.map (fun x ->
                    { AppNode = Some a; AppName = a.Name; Node = None; Comp = Some x
                      BaseId = "t:" + x.Name; FullName = x.Name; Name = x.Name; Source = x.Source; Line = 0; Key = x.Id }))

        // ids: the first of a duplicate keeps the plain id, the next are `~2`, `~3`, in a fixed order
        let ordered =
            matched @ componentOnly
            |> List.sortBy (fun c -> c.BaseId, c.Source, c.Line, c.AppName, c.Key)
        let seen = ref (Map.empty: Map<string, int>)
        let withIds =
            ordered
            |> List.map (fun c ->
                let n = (Map.tryFind c.BaseId seen.Value |> Option.defaultValue 0) + 1
                seen.Value <- seen.Value.Add (c.BaseId, n)
                (if n = 1 then c.BaseId else $"{c.BaseId}~{n}"), c)

        let typeEntity (id: string, c: Candidate) =
            let resps = c.Comp |> Option.map (_.Responsibilities) |> Option.defaultValue []
            let important = c.Comp |> Option.map (_.Important) |> Option.defaultValue []
            { emptyEntity with
                Id = id
                Kind = Type
                Name = c.Name
                FullName = c.FullName
                Annotated = c.Comp.IsSome
                Important = not important.IsEmpty
                Summary = summaryOf resps important ""
                Responsibilities = resps
                NoteworthyFor = c.Comp |> Option.map (_.NoteworthyFor) |> Option.defaultValue []
                Owner = c.AppNode |> Option.map (_.Owner) |> Option.defaultValue ""
                System = c.AppNode |> Option.map systemOf |> Option.defaultValue ""
                App = (match c.AppNode with Some a -> a.Name | None -> c.AppName)
                Repository = c.AppNode |> Option.map (_.Repository) |> Option.defaultValue ""
                Source = c.Source
                Line = c.Line
                Tags = c.Comp |> Option.map (_.Tags) |> Option.defaultValue []
                Members = c.Comp |> Option.map (_.Members) |> Option.defaultValue []
                Constructors = c.Comp |> Option.map (_.Constructors) |> Option.defaultValue []
                Metrics = c.Comp |> Option.bind (_.Metrics) }

        // ---- the metrics of apps and of systems come from the described apps (ADR039): the graph holds them, with the unplaced code
        let unplaced = graph.Unplaced

        let nodeEntity (n: Graph.Node) =
            let system = if n.Kind = Graph.NodeKind.System then n.Name else systemOf n
            { emptyEntity with
                Totals = (match n.Kind with
                          | Graph.NodeKind.System | Graph.NodeKind.App -> n.Metrics
                          | _ -> None)
                Id = nodeEntityId n
                Kind = (match n.Kind with
                        | Graph.NodeKind.System -> System
                        | Graph.NodeKind.User -> User
                        | _ -> App)
                Name = n.Name
                FullName = n.Name
                Annotated = n.HasMeta
                Summary =
                    (if n.Kind = Graph.NodeKind.App && n.Description <> "" then n.Description
                     else summaryOf n.Responsibilities [] n.Description)
                Responsibilities = n.Responsibilities
                Owner = n.Owner
                System = (if n.Kind = Graph.NodeKind.User then "" else system)
                App = (if n.Kind = Graph.NodeKind.App then n.Name else "")
                Repository = n.Repository
                Tech = n.Tech
                AppKind = appKindName n.AppKind
                Tier = n.Tier
                Lifecycle = n.Lifecycle
                Tags = n.Tags }

        let entities = (graph.Nodes |> List.map nodeEntity) @ (withIds |> List.map typeEntity)

        // ---- lookups from the sources of types to their entity ids
        let idOfKey =
            withIds
            |> List.choose (fun (id, c) -> c.Node |> Option.map (fun n -> (c.AppName, n.Key), id))
            |> Map.ofList
        let idOfComponent =
            withIds
            |> List.choose (fun (id, c) -> c.Comp |> Option.map (fun x -> x.Id, id))
            |> Map.ofList
        let nodeEntityIds = graph.Nodes |> List.map (fun n -> n.Id, nodeEntityId n) |> Map.ofList

        // ---- links
        let contains =
            [ for n in graph.Nodes do
                match n.Kind, n.Parent with
                | Graph.NodeKind.App, Some p when nodeById.ContainsKey p ->
                    yield { emptyLink with From = "sys:" + p; To = "app:" + n.Id; Kind = Contains }
                | _ -> ()
              for (id, c) in withIds do
                match c.AppNode with
                | Some a -> yield { emptyLink with From = "app:" + a.Id; To = id; Kind = Contains }
                | None -> () ]

        let typeEdges =
            [ for tg in entityGraphs do
                let known = tg.Nodes |> List.map (_.Key) |> Set.ofList
                for e in tg.Edges |> List.distinct do
                    if e.From <> e.To && known.Contains e.From && known.Contains e.To then
                        match Map.tryFind (tg.App, e.From) idOfKey, Map.tryFind (tg.App, e.To) idOfKey with
                        | Some f, Some t ->
                            yield { emptyLink with From = f; To = t; Kind = (if e.Inherits then Inherits else References) }
                        | _ -> () ]

        let uses =
            [ for a in appNodes do
                for c in a.Components do
                    match Map.tryFind c.Id idOfComponent with
                    | Some from ->
                        for d in c.Uses do
                            match Map.tryFind d.Id idOfComponent with
                            | Some t when t <> from -> yield { emptyLink with From = from; To = t; Kind = Uses; Via = d.Via }
                            | _ -> ()
                    | None -> () ]

        let collaborates =
            [ for e in graph.Edges do
                match Map.tryFind e.From nodeEntityIds, Map.tryFind e.To nodeEntityIds with
                | Some f, Some t ->
                    let link = { emptyLink with Kind = Collaborates; Label = e.Label; Direction = directionName e.Direction; Interaction = Interaction.name e.Interaction; Protocol = e.Protocol; Responsibilities = e.Responsibilities }
                    yield { link with From = f; To = t }
                    // a class connects to the far node it calls (or is called by). Its direction is its own, not the edge's: the edge
                    // has one, but when both apps declare it a class at either end sits on it. A class at the `From` end calls the far
                    // node and one at the `To` end is called by it, unless the link carries events: a consumer is upstream and a
                    // publisher downstream, whichever end they are on (ADR030).
                    let own (caller: bool) =
                        match e.Interaction with
                        | Interaction.Consumes -> "upstream"
                        | Interaction.Publishes -> "downstream"
                        | _ -> if caller then "downstream" else "upstream"
                    let ofClass (c: string) =
                        e.ComponentResponsibilities |> List.tryFind (fun (id, _) -> id = c) |> Option.map snd |> Option.defaultValue []
                    for c in e.FromComponents do
                        match Map.tryFind c idOfComponent with
                        | Some cid -> yield { link with From = cid; To = t; Direction = own true; Responsibilities = ofClass c }
                        | None -> ()
                    for c in e.ToComponents do
                        match Map.tryFind c idOfComponent with
                        | Some cid -> yield { link with From = cid; To = f; Direction = own false; Responsibilities = ofClass c }
                        | None -> ()
                | _ -> () ]

        { assemble entities (contains @ typeEdges @ uses @ collaborates) with Unplaced = unplaced }

    // ------------------------------------------------------------------------------------------ sharing the type graph (ADR038)

    /// Work out which types are an app's, and add up its metrics. `own` holds each app's type graph as the analysers cut it
    /// (the types of its own projects: the projects that declare it, or that join the only app); `pool` the types of the
    /// other projects (one that declares several apps, or none in a solution of several); `edges` every edge of the graph.
    /// - Own types count in their app.
    /// - A pool type counts in an app when it is one of its annotated classes, or an unannotated type its annotated classes
    ///   reach: breadth first over the edges, through unannotated types, stopping at an annotated class (as ADR018); reaching
    ///   an abstract type by use also reaches its implementers. A type several apps reach counts in each of them.
    /// - A pool type no app owns or reaches is unplaced.
    /// The apps come back with their `Metrics` and, when there is a pool, their `Shared` (ADR039): their own totals, the pool types
    /// they count and the unplaced ones, which is all a describe file needs to rebuild system totals. The graphs are the apps' own.
    let attribute (apps: PartitionedApp list) (own: TypeGraph list) (pool: TypeNode list) (edges: TypeEdge list) : Haya.Core.Analysis.App list * TypeGraph list =
        let componentsOf (p: PartitionedApp) = p.App.Components |> List.map (fun c -> c.Name, c.Source) |> Set.ofList
        let annotated = apps |> List.map componentsOf |> List.fold Set.union Set.empty
        let isAnnotated (n: TypeNode) = annotated.Contains (n.Name, n.Source)
        let allNodes = (own |> List.collect (_.Nodes)) @ pool
        let byKey = allNodes |> List.map (fun n -> n.Key, n) |> Map.ofList
        let outgoing = edges |> List.filter (fun e -> e.From <> e.To) |> List.groupBy (fun e -> e.From) |> Map.ofList
        let implementers =
            edges |> List.filter (_.Inherits) |> List.groupBy (_.To) |> List.map (fun (k, es) -> k, es |> List.map (_.From)) |> Map.ofList
        let unannotated (k: string) = match Map.tryFind k byKey with Some n -> not (isAnnotated n) | None -> false
        let reachedFrom (starts: string list) : Set<string> =
            let rec walk (seen: Set<string>) (frontier: string list) =
                if frontier.IsEmpty then seen
                else
                    let next =
                        [ for k in frontier do
                            for e in Map.tryFind k outgoing |> Option.defaultValue [] do
                                yield e.To
                                match Map.tryFind e.To byKey with
                                | Some n when not e.Inherits && n.Abstract ->
                                    yield! Map.tryFind e.To implementers |> Option.defaultValue []
                                | _ -> () ]
                        |> List.filter (fun k -> not (seen.Contains k) && unannotated k)
                        |> List.distinct
                    walk (Set.union seen (Set.ofList next)) next
            walk (Set.ofList starts) starts
        let named (p: PartitionedApp) = match p.App.Info with Some i -> i.Name | None -> ""
        let sharedType (n: TypeNode) : SharedType option =
            n.Metrics |> Option.map (fun m -> { Name = n.Name; Source = n.Source; Annotated = isAnnotated n; Metrics = m })
        let results =
            apps
            |> List.map (fun p ->
                let graph =
                    own |> List.tryFind (fun g -> g.App = named p)
                    |> Option.defaultValue { App = named p; Nodes = []; Edges = [] }
                let mine = componentsOf p
                let starts = allNodes |> List.filter (fun n -> mine.Contains (n.Name, n.Source)) |> List.map (_.Key)
                let reached = if pool.IsEmpty then Set.empty else reachedFrom starts
                let owned =
                    pool |> List.filter (fun n -> if isAnnotated n then mine.Contains (n.Name, n.Source) else reached.Contains n.Key)
                let ownTotals = Totals.ofNodes isAnnotated graph.Nodes
                let totals = Totals.ofNodes isAnnotated (graph.Nodes @ owned) |> Totals.nonEmpty
                let keys (ns: TypeNode list) = ns |> List.choose sharedType |> List.sortBy Totals.sharedIdentity
                p.App, graph, ownTotals, totals, keys owned, owned |> List.map (_.Key))
        let placed = results |> List.collect (fun (_, _, _, _, _, ks) -> ks) |> Set.ofList
        let unplaced = pool |> List.filter (fun n -> not (placed.Contains n.Key)) |> List.choose sharedType |> List.sortBy Totals.sharedIdentity
        let apps' =
            results
            |> List.map (fun (app, _, ownTotals, totals, owned, _) ->
                { app with
                    Metrics = totals
                    // nothing measured in the shared projects (none, or the analyser leaves them unmeasured): the total is all the app's own
                    Shared = if totals.IsNone || (owned.IsEmpty && unplaced.IsEmpty) then None else Some { Own = ownTotals; Types = owned; Unplaced = unplaced } })
        apps', results |> List.map (fun (_, g, _, _, _, _) -> g)

    // ------------------------------------------------------------------------------------------ queries

    let tryFind (index: Index) (id: string) : Entity option = Map.tryFind id index.ById

    /// The links from one entity to another (any kind), in order.
    let linksBetween (index: Index) (from: string) (target: string) : Link list =
        Map.tryFind from index.Outgoing |> Option.defaultValue [] |> List.filter (fun l -> l.To = target)

    /// Entities of a kind, in a system, with an owner and at a lifecycle stage (names compared ignoring case). `None` does
    /// not filter.
    let filter (index: Index) (kind: EntityKind option) (system: string option) (owner: string option) (lifecycle: string option) : Entity list =
        let same (wanted: string option) (actual: string) =
            match wanted with
            | None -> true
            | Some w -> w.Trim().ToLowerInvariant() = actual.ToLowerInvariant()
        index.Entities
        |> List.filter (fun e ->
            (match kind with Some k -> e.Kind = k | None -> true)
            && same system e.System && same owner e.Owner && same lifecycle e.Lifecycle)

    let private kindRank (k: EntityKind) =
        match k with
        | System -> 0
        | App -> 1
        | User -> 2
        | Type -> 3

    /// Entities in a stable browsing order: systems, apps, users, then types; by name within a kind.
    let browseOrder (entities: Entity list) : Entity list =
        entities |> List.sortBy (fun e -> kindRank e.Kind, e.Name.ToLowerInvariant(), e.Id)

    /// Whether `query` names the entity: its name, id (without the `sys:`, `app:`, `user:` or `t:` prefix, with or
    /// without the leading `<system>_`) or full name equals it, ignoring case, spaces, `_` and `-`.
    let namedBy (query: string) : Entity -> bool =
        let norm (s: string) =
            s.ToLowerInvariant() |> String.filter (fun c -> c <> ' ' && c <> '_' && c <> '-')
        let q = norm query
        fun e ->
            let id =
                match e.Id.IndexOf ':' with
                | -1 -> e.Id
                | i -> e.Id.Substring(i + 1)
            let sysPrefix = e.System.ToLowerInvariant().Replace(' ', '_') + "_"
            let dropped =
                if e.System <> "" && id.ToLowerInvariant().StartsWith sysPrefix then id.Substring sysPrefix.Length else id
            q <> "" && [ e.Name; id; dropped; e.FullName ] |> List.exists (fun c -> norm c = q)

    /// Stable re-sort that moves the entities named by `query` (see `namedBy`) to the top (systems, apps, users, then
    /// types); every other entity keeps its incoming order.
    let exactFirst (query: string) (entities: Entity list) : Entity list =
        let exact, rest = entities |> List.partition (namedBy query)
        (exact |> List.sortBy (fun e -> kindRank e.Kind)) @ rest

    /// `depth` meaning no limit: follow links until nothing new is reached.
    [<Literal>]
    let AllDepth = System.Int32.MaxValue

    /// The entities within `depth` links (at least 1; `AllDepth` for no limit) of `id`, as a tree: each child carries the
    /// link it was reached by. Breadth-first, an entity once (the first, shortest way it is reached), so cycles end.
    /// `kinds` empty follows every link kind.
    let neighbours (index: Index) (id: string) (way: Way) (kinds: LinkKind list) (depth: int) : Tree option =
        match tryFind index id with
        | None -> None
        | Some root ->
            let depth = max 1 depth
            let allowed (l: Link) = kinds.IsEmpty || List.contains l.Kind kinds
            let step (from: string) : (Link * Way * string) list =
                let outs =
                    if way = In then [] else
                    Map.tryFind from index.Outgoing |> Option.defaultValue []
                    |> List.filter allowed |> List.map (fun l -> l, Out, l.To)
                let ins =
                    if way = Out then [] else
                    Map.tryFind from index.Incoming |> Option.defaultValue []
                    |> List.filter allowed |> List.map (fun l -> l, In, l.From)
                (outs @ ins) |> List.sortBy (fun (l, w, other) -> (if w = Out then 0 else 1), LinkKind.rank l.Kind, other, l.Label)
            // one breadth-first level: the new (parent, link, way, entity) in order, with the visited set updated
            let level (parents: string list) (visited: Set<string>) =
                let mutable visited = visited
                let found = ResizeArray<string * Link * Way * Entity>()
                for parent in parents do
                    for (l, w, other) in step parent do
                        if not (visited.Contains other) then
                            match tryFind index other with
                            | Some e ->
                                visited <- visited.Add other
                                found.Add (parent, l, w, e)
                            | None -> ()
                List.ofSeq found, visited
            let rec levels (frontier: string list) (visited: Set<string>) (remaining: int) (acc: (string * Link * Way * Entity) list) =
                if remaining = 0 || frontier.IsEmpty then acc
                else
                    let found, visited = level frontier visited
                    levels (found |> List.map (fun (_, _, _, e) -> e.Id)) visited (remaining - 1) (acc @ found)
            let found = levels [ id ] (Set.ofList [ id ]) depth []
            // each entity hangs under the one it was reached from
            let byParent = found |> List.groupBy (fun (p, _, _, _) -> p) |> Map.ofList
            let rec branches (parent: string) : Branch list =
                Map.tryFind parent byParent
                |> Option.defaultValue []
                |> List.map (fun (_, l, w, e) -> { Link = l; Way = w; Entity = e; Children = branches e.Id })
            Some { Root = root; Branches = branches id }

    /// The links in and out of an entity at depth 1, each with the entity at the other end.
    let links (index: Index) (id: string) : LinkSummary =
        let pick (m: Map<string, Link list>) (other: Link -> string) =
            Map.tryFind id m |> Option.defaultValue []
            |> List.choose (fun l -> tryFind index (other l) |> Option.map (fun e -> l, e))
        { Out = pick index.Outgoing (_.To); In = pick index.Incoming (_.From) }

    /// Options of `impactWith`.
    type ImpactOptions =
        { /// Also follow events (ADR030): when the walk reaches an app that publishes to a node `X` (a collaborator with
          /// `Interaction = Publishes`), every app that consumes from `X` (`Interaction = Consumes`) is affected at the next hop,
          /// and what depends on it after that. `X` is whatever both name: a queue or broker (declared as its own app or only
          /// as a collaborator), an app, a system. Nothing is read from the kind of `X` or from any text.
          ThroughEvents: bool }

    /// What is affected when an app, a system, or a type's app goes down: the apps that depend on it, directly or
    /// transitively (`Collaborates` links between apps only, followed inbound; a link is `From` depends on `To`, whichever
    /// the collaborator's direction). `hop` is the shortest distance. Class level links are ignored. The users (people, agents,
    /// mobile apps) of the root or of any affected app are listed apart in `Users`; they never count as affected apps. A system
    /// only counts when something depends on it and it has no apps. `None` when `id` is unknown or has no app.
    let impactWith (options: ImpactOptions) (index: Index) (id: string) : Impact option =
        let isNode (i: string) = i.StartsWith "app:" || i.StartsWith "sys:"
        let appsOf (sysId: string) =
            Map.tryFind sysId index.Outgoing |> Option.defaultValue []
            |> List.filter (fun l -> l.Kind = Contains && l.To.StartsWith "app:")
            |> List.map (_.To)
        match tryFind index id with
        | None -> None
        | Some root ->
            let roots =
                match root.Kind with
                | App -> [ root.Id ]
                | System -> (match appsOf root.Id with [] -> [ root.Id ] | xs -> xs)
                | Type ->
                    index.Entities
                    |> List.filter (fun e -> e.Kind = App && e.Name = root.App && root.App <> "")
                    |> List.map (_.Id)
                | User -> []
            if roots.IsEmpty then None else
            let collaboration (l: Link) = l.Kind = Collaborates && isNode l.From && isNode l.To
            // the nodes `p` publishes to
            let publishedTo (p: string) =
                Map.tryFind p index.Outgoing |> Option.defaultValue []
                |> List.filter (fun l -> collaboration l && l.Interaction = "publishes")
                |> List.map (_.To)
                |> List.distinct
            // the apps that consume from `x`, with their link to it
            let consumersOf (x: string) =
                Map.tryFind x index.Incoming |> Option.defaultValue []
                |> List.filter (fun l -> collaboration l && l.Interaction = "consumes" && l.From.StartsWith "app:")
                |> List.map (fun l -> l.From, l)
            let dependents (target: string) =
                let inbound =
                    Map.tryFind target index.Incoming |> Option.defaultValue []
                    |> List.filter collaboration
                    |> List.map (fun l -> l.From, l, (None: string option))
                let consumers =
                    if options.ThroughEvents then
                        publishedTo target
                        |> List.collect (fun x -> consumersOf x |> List.map (fun (c, l) -> c, l, Some x))
                    else []
                inbound @ consumers |> List.distinctBy (fun (i, _, _) -> i)
            let rec walk (visited: Set<string>) (frontier: string list) (hop: int) (acc: (string * int * string * Link * string option) list) =
                let next =
                    frontier
                    |> List.collect (fun p -> dependents p |> List.map (fun (i, l, q) -> i, hop, p, l, q))
                    |> List.distinctBy (fun (i, _, _, _, _) -> i)
                    |> List.filter (fun (i, _, _, _, _) -> not (visited.Contains i))
                if next.IsEmpty then acc
                else
                    let ids = next |> List.map (fun (i, _, _, _, _) -> i)
                    walk (Set.union visited (Set.ofList ids)) ids (hop + 1) (acc @ next)
            let found = walk (Set.ofList roots) roots 1 []
            let entityOr (i: string) = tryFind index i |> Option.defaultValue { emptyEntity with Id = i }
            let affected =
                found
                |> List.choose (fun (i, hop, parent, link, queue) ->
                    tryFind index i
                    |> Option.map (fun e ->
                        ({ Entity = e; Hop = hop; Needs = entityOr parent; Link = link
                           Queue = queue |> Option.map entityOr } : Affected)))
                |> List.sortBy (fun a -> a.Hop, a.Entity.Name, a.Entity.Id)
            let teams =
                affected
                |> List.groupBy (fun a -> if a.Entity.Owner = "" then "(unknown)" else a.Entity.Owner)
                |> List.map (fun (o, xs) -> o, xs |> List.map (fun a -> a.Entity.Name) |> List.distinct |> List.sort)
                |> List.sortBy fst
            let users =
                (roots @ (affected |> List.map (fun a -> a.Entity.Id)))
                |> List.collect (fun target ->
                    Map.tryFind target index.Incoming |> Option.defaultValue []
                    |> List.filter (fun l -> l.Kind = Collaborates && l.From.StartsWith "user:")
                    |> List.choose (fun l ->
                        tryFind index l.From |> Option.map (fun u -> ({ User = u; Uses = entityOr target } : AffectedUser))))
                |> List.distinctBy (fun u -> u.User.Id)
                |> List.sortBy (fun u -> u.User.Name, u.User.Id)
            // an app of kind Queue that publishes and consumes are not said of: the walk cannot follow it
            let unmarked =
                if not options.ThroughEvents then 0 else
                index.Links
                |> List.filter (fun l ->
                    collaboration l && l.Interaction = ""
                    && (match tryFind index l.To, tryFind index l.From with
                        | Some t, Some f -> (t.Kind = App && t.AppKind = "Queue") || (f.Kind = App && f.AppKind = "Queue")
                        | _ -> false))
                |> List.length
            Some { Root = root; Affected = affected; Teams = teams; Users = users; UnmarkedQueueLinks = unmarked }

    /// `impactWith` without events: the inbound dependency graph.
    let impact (index: Index) (id: string) : Impact option = impactWith { ThroughEvents = false } index id

    /// The text a lexical search engine (BM25) indexes for an entity. The first line is its id; then its name (and the
    /// name split into words), qualified name, kind, summary, responsibilities, owner, system, app, the names of its
    /// lifecycle, tier, members, and the names and labels of the entities it collaborates with.
    let document (index: Index) (e: Entity) : string =
        let nonEmpty (xs: string list) = xs |> List.filter (fun x -> x <> "")
        let collaborators =
            let out = Map.tryFind e.Id index.Outgoing |> Option.defaultValue [] |> List.map (fun l -> l, l.To)
            let inn = Map.tryFind e.Id index.Incoming |> Option.defaultValue [] |> List.map (fun l -> l, l.From)
            (out @ inn)
            |> List.filter (fun (l, _) -> l.Kind = Collaborates)
            |> List.collect (fun (l, other) ->
                let name = tryFind index other |> Option.map (_.Name) |> Option.defaultValue ""
                nonEmpty [ name; Text.spaced name; l.Label; l.Protocol ])
        let members =
            e.Members |> List.collect (fun m -> [ m.Name; Text.spaced m.Name ])
        nonEmpty
            [ yield e.Id
              yield e.Name
              yield Text.spaced e.Name
              yield e.FullName
              yield Text.spaced e.FullName
              yield EntityKind.name e.Kind
              yield e.Summary
              yield! e.Responsibilities
              yield e.Owner
              yield e.System
              yield e.App
              yield Text.spaced e.App
              yield e.Lifecycle
              yield e.Tier
              yield! e.Tags
              yield! members
              yield! collaborators ]
        |> List.distinct
        |> String.concat "\n"

    // ------------------------------------------------------------------------------------------ json

    module Json =
        let str (s: string) = JsonValue.String s
        let int (i: int) = JsonValue.Integer (int64 i)
        let record (props: (string * JsonValue) list) = props |> List.toArray |> JsonValue.Record
        let array (f: 'a -> JsonValue) (xs: 'a list) = xs |> List.map f |> List.toArray |> JsonValue.Array
        let strings (xs: string list) = array str xs

        let prop (name: string) (value: JsonValue) =
            match value with
            | JsonValue.Record props -> props |> Array.tryFind (fun (k, _) -> k = name) |> Option.map snd
            | _ -> None

        let getStr (name: string) (value: JsonValue) =
            match prop name value with
            | Some (JsonValue.String s) -> s
            | _ -> ""

        let getInt (name: string) (value: JsonValue) =
            match prop name value with
            | Some (JsonValue.Integer i) -> Operators.int i
            | Some (JsonValue.Float f) -> Operators.int f
            | _ -> 0

        let getBool (name: string) (value: JsonValue) =
            match prop name value with
            | Some (JsonValue.Boolean b) -> b
            | _ -> false

        let items (name: string) (value: JsonValue) =
            match prop name value with
            | Some (JsonValue.Array xs) -> xs |> Array.toList
            | _ -> []

    let private optional (name: string) (value: string) = if value = "" then [] else [ name, Json.str value ]

    let private memberJson (m: Member) =
        Json.record
            [ "name", Json.str m.Name
              "kind", Json.str (match m.Kind with MemberKind.Method -> "method" | MemberKind.Property -> "property" | MemberKind.Field -> "field" | _ -> "event")
              "type", Json.str m.Type
              if m.Kind = MemberKind.Method then
                  "parameters", m.Parameters |> Json.array (fun p -> Json.record [ "name", Json.str p.Name; "type", Json.str p.Type ]) ]

    /// An entity as JSON. Empty parts are left out. `full` adds the constructors and members.
    let entityJson (full: bool) (e: Entity) : JsonValue =
        Json.record
            [ "id", Json.str e.Id
              "kind", Json.str (EntityKind.name e.Kind)
              "name", Json.str e.Name
              if e.FullName <> e.Name then yield! optional "fullName" e.FullName
              if e.Kind = Type then "annotated", JsonValue.Boolean e.Annotated
              if e.Important then "important", JsonValue.Boolean true
              yield! optional "summary" e.Summary
              if not e.Responsibilities.IsEmpty then "responsibilities", Json.strings e.Responsibilities
              if not e.NoteworthyFor.IsEmpty then "noteworthyFor", Json.strings e.NoteworthyFor
              yield! optional "owner" e.Owner
              yield! optional "system" e.System
              yield! optional "app" e.App
              yield! optional "repository" e.Repository
              yield! optional "source" e.Source
              if e.Line > 0 then "line", Json.int e.Line
              yield! optional "tech" e.Tech
              yield! optional "appKind" e.AppKind
              yield! optional "tier" e.Tier
              yield! optional "lifecycle" e.Lifecycle
              if not e.Tags.IsEmpty then "tags", Json.strings e.Tags
              if full && not e.Constructors.IsEmpty then
                  "constructors", e.Constructors |> Json.array (Json.array (fun p -> Json.record [ "name", Json.str p.Name; "type", Json.str p.Type ]))
              if full && not e.Members.IsEmpty then "members", e.Members |> Json.array memberJson ]

    let linkJson (l: Link) : JsonValue =
        Json.record
            [ "from", Json.str l.From
              "to", Json.str l.To
              "kind", Json.str (LinkKind.name l.Kind)
              yield! optional "label" l.Label
              if not l.Via.IsEmpty then "via", Json.strings l.Via
              yield! optional "direction" l.Direction
              yield! optional "interaction" l.Interaction
              yield! optional "protocol" l.Protocol
              if not l.Responsibilities.IsEmpty then "responsibilities", Json.strings l.Responsibilities ]

    // ------------------------------------------------------------------------------------------ persistence

    /// What is written to disk: the raw inputs, not the derived index. `Describe` is the describe document (at
    /// `Detail.Members`), so the apps are read with `Decode`; the index is rebuilt with `Graph.ofApps` and `ofGraph`.
    type Persisted =
        { Version: string
          CreatedAt: string
          Inputs: string list
          /// Search mode the docs index was built for: `lexical` or `hybrid`. Absent in older indexes (read as `lexical`).
          Search: string
          Describe: JsonValue
          TypeGraphs: TypeGraph list }

    /// The persisted form of apps (as the describe document at `Detail.Members`) and their type graphs.
    let persist (createdAt: string) (inputs: string list) (search: string) (apps: Haya.Core.Analysis.App list) (typeGraphs: TypeGraph list) : Persisted =
        { Version = Version
          CreatedAt = createdAt
          Inputs = inputs
          Search = search
          Describe = Encode.description Describe.Version Detail.Members apps
          TypeGraphs = typeGraphs }

    /// The apps held in a persisted index.
    let apps (p: Persisted) : Result<Haya.Core.Analysis.App list, string> = Decode.appsOfJson p.Describe

    let private typeGraphJson (tg: TypeGraph) =
        let node (n: TypeNode) =
            Json.record
                [ "key", Json.str n.Key
                  "name", Json.str n.Name
                  "source", Json.str n.Source
                  "abstract", JsonValue.Boolean n.Abstract
                  "line", Json.int n.Line
                  // optional (0.5): only written when the type was measured
                  match n.Metrics with
                  | Some m -> "metrics", Encode.codeMetrics m
                  | None -> () ]
        let edge (e: TypeEdge) =
            Json.record [ "from", Json.str e.From; "to", Json.str e.To; "inherits", JsonValue.Boolean e.Inherits ]
        Json.record
            [ "app", Json.str tg.App
              "nodes", tg.Nodes |> Json.array node
              "edges", tg.Edges |> Json.array edge ]

    let private typeGraphOfJson (v: JsonValue) : TypeGraph =
        { App = Json.getStr "app" v
          Nodes =
              Json.items "nodes" v
              |> List.map (fun n ->
                  { Key = Json.getStr "key" n; Name = Json.getStr "name" n; Source = Json.getStr "source" n
                    Abstract = Json.getBool "abstract" n; Line = Json.getInt "line" n; Metrics = Decode.optionalMetrics n })
          Edges =
              Json.items "edges" v
              |> List.map (fun e -> { From = Json.getStr "from" e; To = Json.getStr "to" e; Inherits = Json.getBool "inherits" e }) }

    /// `index.json`: `{ version, createdAt, inputs, search, describe, typeGraphs }`.
    let encode (p: Persisted) : string =
        Json.record
            [ "version", Json.str p.Version
              "createdAt", Json.str p.CreatedAt
              "inputs", Json.strings p.Inputs
              "search", Json.str p.Search
              "describe", p.Describe
              "typeGraphs", p.TypeGraphs |> Json.array typeGraphJson ]
        |> Serializer.toJson

    let decode (text: string) : Result<Persisted, string> =
        try
            let doc = JsonValue.Parse text
            match Json.prop "describe" doc with
            | None -> Error "Not a haya index: no 'describe' document"
            | Some _ when Json.getStr "version" doc <> Version ->
                let found = Json.getStr "version" doc
                Error $"The cache was written by another version of haya (index format {found}, this is {Version})"
            | Some describe ->
                match Decode.appsOfJson describe with
                | Error e -> Error e
                | Ok _ ->
                    Ok { Version = Json.getStr "version" doc
                         CreatedAt = Json.getStr "createdAt" doc
                         Inputs = Json.items "inputs" doc |> List.map (fun x -> match x with JsonValue.String s -> s | _ -> "")
                         Search = (match Json.prop "search" doc with Some (JsonValue.String s) when s <> "" -> s | _ -> "lexical")
                         Describe = describe
                         TypeGraphs = Json.items "typeGraphs" doc |> List.map typeGraphOfJson }
        with e -> Error $"Could not parse the haya index: {e.Message}"
