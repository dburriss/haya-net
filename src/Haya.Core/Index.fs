namespace Haya.Core

open Flexi.Json
open Haya.Core.Analysis

/// A searchable, traversable index over the resolved `Graph.Graph` plus the type graph (every class and interface of
/// the analysed source): entities (systems, apps, persons, types), the links between them, query functions and compact
/// text renderers meant for a coding agent to read. Built on `Graph.ofApps`; nothing about ids, default systems,
/// components or collaborator resolution is re-derived here. Free of reflection so it compiles under Fable.
module Index =

    /// Version of the persisted index document.
    [<Literal>]
    let Version = "0.1"

    module private Text =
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
        | Person
        | Type

    module EntityKind =
        let name (k: EntityKind) =
            match k with
            | System -> "system"
            | App -> "app"
            | Person -> "person"
            | Type -> "type"

        let tryParse (s: string) =
            match s.Trim().ToLowerInvariant() with
            | "system" -> Some System
            | "app" -> Some App
            | "person" -> Some Person
            | "type" -> Some Type
            | _ -> None

    type LinkKind =
        | Contains
        | References
        | Inherits
        | DependsOn
        | Collaborates

    module LinkKind =
        let name (k: LinkKind) =
            match k with
            | Contains -> "contains"
            | References -> "references"
            | Inherits -> "inherits"
            | DependsOn -> "dependsOn"
            | Collaborates -> "collaborates"

        let rank (k: LinkKind) =
            match k with
            | Contains -> 0
            | References -> 1
            | Inherits -> 2
            | DependsOn -> 3
            | Collaborates -> 4

        let tryParse (s: string) =
            match s.Trim().ToLowerInvariant() with
            | "contains" -> Some Contains
            | "references" -> Some References
            | "inherits" -> Some Inherits
            | "dependson" -> Some DependsOn
            | "collaborates" -> Some Collaborates
            | _ -> None

    /// The type graph of one analysed app (`App` is the app's name from its Meta, "" when it has none).
    type TypeGraph = { App: string; Nodes: TypeNode list; Edges: TypeEdge list }

    type Entity =
        { /// `sys:<node id>`, `app:<node id>`, `person:<node id>` or `t:<FQN>` (`~2`, `~3` on a duplicate).
          Id: string
          Kind: EntityKind
          Name: string
          /// The namespace-qualified name of a type; the name otherwise.
          FullName: string
          /// A type that carries a `[Responsibility]` or `[Collaborator]` (a component of its app).
          Annotated: bool
          /// The first responsibility, else the description; "" when neither.
          Summary: string
          Responsibilities: string list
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
          /// Annotated types at `Detail.Members` only.
          Members: Member list
          Constructors: Parameter list list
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
          /// `DependsOn`: the unannotated types in between.
          Via: string list
          /// `Collaborates`: "upstream" or "downstream". "" otherwise.
          Direction: string
          Protocol: string }

    type Index =
        { Entities: Entity list
          Links: Link list
          ById: Map<string, Entity>
          Outgoing: Map<string, Link list>
          Incoming: Map<string, Link list> }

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
          /// The collaborates link connecting this app to `Needs`; for an event consumer, the link to the queue.
          Link: Link
          /// The queue the app was reached through (`ThroughEvents`), None for a direct dependency.
          Queue: Entity option }

    type Impact =
        { Root: Entity
          Affected: Affected list
          Teams: (string * string list) list }

    // ------------------------------------------------------------------------------------------ building

    let private emptyEntity : Entity =
        { Id = ""; Kind = Type; Name = ""; FullName = ""; Annotated = false; Summary = ""; Responsibilities = []
          Owner = ""; System = ""; App = ""; Repository = ""; Source = ""; Line = 0; Members = []; Constructors = []
          Tech = ""; AppKind = ""; Tier = ""; Lifecycle = "" }

    let private emptyLink : Link =
        { From = ""; To = ""; Kind = Contains; Label = ""; Via = []; Direction = ""; Protocol = "" }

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
        | Graph.NodeKind.Person -> "person:" + n.Id
        | _ -> "app:" + n.Id

    let private sortLinks (links: Link list) =
        links
        |> List.distinct
        |> List.sortBy (fun l -> l.From, l.To, LinkKind.rank l.Kind, l.Label, String.concat "\u0001" l.Via, l.Protocol, l.Direction)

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
          Incoming = group (_.To) }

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
        let findApp (name: string) =
            if name = "" then None
            else
                match appNodes |> List.tryFind (fun n -> n.Name = name) with
                | Some n -> Some n
                | None -> appNodes |> List.tryFind (fun n -> n.Name.ToLowerInvariant() = name.ToLowerInvariant())
        let systemOf (n: Graph.Node) =
            n.Parent |> Option.bind (fun p -> Map.tryFind p nodeById) |> Option.map (_.Name) |> Option.defaultValue ""
        let summaryOf (resps: string list) (description: string) =
            match resps with
            | r :: _ -> r
            | [] -> description

        // ---- the type entities: one candidate per type node; the components with no type node join them
        let typeCandidates =
            typeGraphs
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
            { emptyEntity with
                Id = id
                Kind = Type
                Name = c.Name
                FullName = c.FullName
                Annotated = c.Comp.IsSome
                Summary = summaryOf resps ""
                Responsibilities = resps
                Owner = c.AppNode |> Option.map (_.Owner) |> Option.defaultValue ""
                System = c.AppNode |> Option.map systemOf |> Option.defaultValue ""
                App = (match c.AppNode with Some a -> a.Name | None -> c.AppName)
                Repository = c.AppNode |> Option.map (_.Repository) |> Option.defaultValue ""
                Source = c.Source
                Line = c.Line
                Members = c.Comp |> Option.map (_.Members) |> Option.defaultValue []
                Constructors = c.Comp |> Option.map (_.Constructors) |> Option.defaultValue [] }

        let nodeEntity (n: Graph.Node) =
            let system = if n.Kind = Graph.NodeKind.System then n.Name else systemOf n
            { emptyEntity with
                Id = nodeEntityId n
                Kind = (match n.Kind with
                        | Graph.NodeKind.System -> System
                        | Graph.NodeKind.Person -> Person
                        | _ -> App)
                Name = n.Name
                FullName = n.Name
                Annotated = n.HasMeta
                Summary = summaryOf n.Responsibilities n.Description
                Responsibilities = n.Responsibilities
                Owner = n.Owner
                System = (if n.Kind = Graph.NodeKind.Person then "" else system)
                App = (if n.Kind = Graph.NodeKind.App then n.Name else "")
                Repository = n.Repository
                Tech = n.Tech
                AppKind = appKindName n.AppKind
                Tier = n.Tier
                Lifecycle = n.Lifecycle }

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
            [ for tg in typeGraphs do
                let known = tg.Nodes |> List.map (_.Key) |> Set.ofList
                for e in tg.Edges |> List.distinct do
                    if e.From <> e.To && known.Contains e.From && known.Contains e.To then
                        match Map.tryFind (tg.App, e.From) idOfKey, Map.tryFind (tg.App, e.To) idOfKey with
                        | Some f, Some t ->
                            yield { emptyLink with From = f; To = t; Kind = (if e.Inherits then Inherits else References) }
                        | _ -> () ]

        let dependsOn =
            [ for a in appNodes do
                for c in a.Components do
                    match Map.tryFind c.Id idOfComponent with
                    | Some from ->
                        for d in c.DependsOn do
                            match Map.tryFind d.Id idOfComponent with
                            | Some t when t <> from -> yield { emptyLink with From = from; To = t; Kind = DependsOn; Via = d.Via }
                            | _ -> ()
                    | None -> () ]

        let collaborates =
            [ for e in graph.Edges do
                match Map.tryFind e.From nodeEntityIds, Map.tryFind e.To nodeEntityIds with
                | Some f, Some t ->
                    let link = { emptyLink with Kind = Collaborates; Label = e.Label; Direction = directionName e.Direction; Protocol = e.Protocol }
                    yield { link with From = f; To = t }
                    // a class connects to the far node it calls (or is called by)
                    for c in e.FromComponents do
                        match Map.tryFind c idOfComponent with
                        | Some cid -> yield { link with From = cid; To = t }
                        | None -> ()
                    for c in e.ToComponents do
                        match Map.tryFind c idOfComponent with
                        | Some cid -> yield { link with From = cid; To = f }
                        | None -> ()
                | _ -> () ]

        assemble entities (contains @ typeEdges @ dependsOn @ collaborates)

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
        | Person -> 2
        | Type -> 3

    /// Entities in a stable browsing order: systems, apps, persons, then types; by name within a kind.
    let browseOrder (entities: Entity list) : Entity list =
        entities |> List.sortBy (fun e -> kindRank e.Kind, e.Name.ToLowerInvariant(), e.Id)

    /// Whether `query` names the entity: its name, id (without the `sys:`, `app:`, `person:` or `t:` prefix, with or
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

    /// Stable re-sort that moves the entities named by `query` (see `namedBy`) to the top (systems, apps, persons, then
    /// types); every other entity keeps its incoming order.
    let exactFirst (query: string) (entities: Entity list) : Entity list =
        let exact, rest = entities |> List.partition (namedBy query)
        (exact |> List.sortBy (fun e -> kindRank e.Kind)) @ rest

    /// The entities within `depth` links (1 or 2; clamped) of `id`, as a tree: each child carries the link it was reached
    /// by. Breadth-first, an entity once (the first, shortest way it is reached). `kinds` empty follows every link kind.
    let neighbours (index: Index) (id: string) (way: Way) (kinds: LinkKind list) (depth: int) : Tree option =
        match tryFind index id with
        | None -> None
        | Some root ->
            let depth = max 1 (min 2 depth)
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
            let first, visited = level [ id ] (Set.ofList [ id ])
            let second =
                if depth < 2 then [] else
                fst (level (first |> List.map (fun (_, _, _, e) -> e.Id)) visited)
            // each second level entity hangs under the first level entity it was reached from
            let branch (_, l, w, e: Entity) =
                { Link = l; Way = w; Entity = e
                  Children =
                      second
                      |> List.filter (fun (p, _, _, _) -> p = e.Id)
                      |> List.map (fun (_, l2, w2, e2) -> { Link = l2; Way = w2; Entity = e2; Children = [] }) }
            Some { Root = root; Branches = first |> List.map branch }

    /// The links in and out of an entity at depth 1, each with the entity at the other end.
    let links (index: Index) (id: string) : LinkSummary =
        let pick (m: Map<string, Link list>) (other: Link -> string) =
            Map.tryFind id m |> Option.defaultValue []
            |> List.choose (fun l -> tryFind index (other l) |> Option.map (fun e -> l, e))
        { Out = pick index.Outgoing (_.To); In = pick index.Incoming (_.From) }

    /// Options of `impactWith`.
    type ImpactOptions =
        { /// Also follow events: when the walk reaches an app that publishes to a queue app, the apps that consume from
          /// that queue are affected at the next hop (and what depends on them). Publish or consume is read from the
          /// collaborator's data description (`isPublish`), the model has no direction for it.
          ThroughEvents: bool }

    /// A collaborator's data description reads as publishing: publish, produce, emit, announce, send event(s), write to
    /// topic. Anything else on a queue counts as consuming. A text heuristic, see ADR021 (Consequences).
    let isPublish (text: string) : bool =
        System.Text.RegularExpressions.Regex.IsMatch
            (text, @"\b(publish(es|ed|ing)?|produc(e|es|ed|ing)|emit(s|ted|ting)?|announc(e|es|ed|ing)|sends? events?|writes? to (the )?topic)\b",
             System.Text.RegularExpressions.RegexOptions.IgnoreCase)

    /// What is affected when an app, a system, or a type's app goes down: the apps that depend on it, directly or
    /// transitively (`Collaborates` links between apps only, followed inbound; a link is `From` depends on `To`, whichever
    /// the collaborator's direction). `hop` is the shortest distance. People and class level links are ignored. A system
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
                | Person -> []
            if roots.IsEmpty then None else
            let isQueue (i: string) =
                match tryFind index i with
                | Some e -> e.Kind = App && e.AppKind = "Queue"
                | None -> false
            // the apps at the other end of a collaboration with queue `q`, with the link (its label is the data description)
            let participants (q: string) =
                (Map.tryFind q index.Incoming |> Option.defaultValue [] |> List.map (fun l -> l.From, l))
                @ (Map.tryFind q index.Outgoing |> Option.defaultValue [] |> List.map (fun l -> l.To, l))
                |> List.filter (fun (other, l) -> l.Kind = Collaborates && other.StartsWith "app:" && other <> q)
            let consumersOf (q: string) =
                participants q |> List.filter (fun (_, l) -> not (isPublish l.Label))
            let publishedQueues (p: string) =
                participants p
                |> List.filter (fun (other, l) -> isQueue other && isPublish l.Label)
                |> List.map fst
                |> List.distinct
            let dependents (target: string) =
                let inbound =
                    Map.tryFind target index.Incoming |> Option.defaultValue []
                    |> List.filter (fun l -> l.Kind = Collaborates && isNode l.From && isNode l.To)
                    |> List.map (fun l -> l.From, l, (None: string option))
                let consumers =
                    if options.ThroughEvents then
                        publishedQueues target
                        |> List.collect (fun q -> consumersOf q |> List.map (fun (c, l) -> c, l, Some q))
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
            Some { Root = root; Affected = affected; Teams = teams }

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
              yield! members
              yield! collaborators ]
        |> List.distinct
        |> String.concat "\n"

    // ------------------------------------------------------------------------------------------ rendering

    let private location (e: Entity) =
        if e.Source = "" then "" elif e.Line > 0 then $"{e.Source}:{e.Line}" else e.Source

    let private headline (e: Entity) =
        let summary = if e.Summary = "" then "" else " — " + Text.short 80 e.Summary
        let lifecycle =
            if e.Kind = App && e.Lifecycle <> "" && e.Lifecycle.ToLowerInvariant() <> "production" then $" [{e.Lifecycle}]" else ""
        $"{e.Id}  {EntityKind.name e.Kind}  {e.Name}{lifecycle}{summary}"

    /// One line per hit: `<id>  <kind>  <name> — <summary>  <source:line>`; a hint to narrow or page when more remain.
    let renderFind (hits: Entity list) (total: int) (offset: int) : string =
        let lines =
            hits
            |> List.map (fun e ->
                let loc = location e
                headline e + (if loc = "" then "" else "  " + loc))
        let remaining = total - offset - hits.Length
        let tail =
            if hits.IsEmpty then [ "No matches." ]
            elif remaining > 0 then
                [ $"... {remaining} more of {total}. Next page: --offset {offset + hits.Length}. Narrow with --kind (system|app|person|type) or --system <name>." ]
            else []
        lines @ tail |> String.concat "\n"

    let private linkText (l: Link) =
        match l.Kind with
        | DependsOn -> if l.Via.IsEmpty then "dependsOn" else "dependsOn via " + String.concat " → " l.Via
        | Collaborates ->
            let label = if l.Label = "" then "" else $" \"{l.Label}\""
            let protocol = if l.Protocol = "" then "" else $" [{l.Protocol}]"
            "collaborates" + label + protocol
        | k -> LinkKind.name k

    /// The most lines `renderNeighbours` writes.
    [<Literal>]
    let MaxNeighbourLines = 60

    /// An indented tree. `->` is a link leaving the parent, `<-` one arriving at it. Capped at about 60 lines.
    let renderNeighbours (tree: Tree) : string =
        let rec lines (indent: int) (b: Branch) : string list =
            let arrow = if b.Way = Out then "->" else "<-"
            let self = String.replicate indent "  " + $"{arrow} {linkText b.Link}  {headline b.Entity}"
            self :: (b.Children |> List.collect (lines (indent + 1)))
        let body = tree.Branches |> List.collect (lines 1)
        let all = headline tree.Root :: (if body.IsEmpty then [ "  (no links)" ] else body)
        if all.Length <= MaxNeighbourLines then String.concat "\n" all
        else
            let hidden = all.Length - MaxNeighbourLines
            let kept = all |> List.truncate MaxNeighbourLines
            let hint = $"... {hidden} more lines. Narrow with --edges <kinds>, --depth 1 or --direction out|in."
            String.concat "\n" (kept @ [ hint ])

    let private counts (xs: (Link * Entity) list) =
        xs
        |> List.countBy (fun (l, _) -> l.Kind)
        |> List.sortBy (fun (k, _) -> LinkKind.rank k)
        |> List.map (fun (k, n) -> $"{LinkKind.name k} {n}")
        |> fun cs -> if cs.IsEmpty then "none" else String.concat ", " cs

    let private memberLine (m: Member) =
        let kind = match m.Kind with MemberKind.Method -> "method" | MemberKind.Property -> "property" | MemberKind.Field -> "field" | _ -> "event"
        match m.Kind with
        | MemberKind.Method ->
            let ps = m.Parameters |> List.map (fun p -> $"{p.Type} {p.Name}") |> String.concat ", "
            $"  {kind} {m.Name}({ps}): {m.Type}"
        | _ -> $"  {kind} {m.Name}: {m.Type}"

    /// Detail of one entity. Concise: id, kind, name, location, responsibilities, owner, system, app and counts of links
    /// in and out by kind. `full` also lists members, constructors and the in and out neighbours (depth 1) with their ids.
    let renderGet (e: Entity) (summary: LinkSummary) (full: bool) : string =
        let field (name: string) (value: string) = if value = "" then [] else [ $"{name}: {value}" ]
        let loc = location e
        let neighbourLines (arrow: string) (xs: (Link * Entity) list) =
            let shown = xs |> List.truncate 30
            let more = if xs.Length > shown.Length then [ $"  ... {xs.Length - shown.Length} more" ] else []
            (shown |> List.map (fun (l, o) -> $"  {arrow} {linkText l}  {headline o}")) @ more
        [ yield $"{e.Id}  {EntityKind.name e.Kind}  {e.Name}"
          if e.FullName <> "" && e.FullName <> e.Name then yield! field "name" e.FullName
          yield! field "at" loc
          if not e.Responsibilities.IsEmpty then
              yield "responsibilities:"
              yield! e.Responsibilities |> List.map (fun r -> "  - " + r)
          elif e.Summary <> "" then yield! field "about" e.Summary
          yield! field "owner" e.Owner
          yield! field "system" e.System
          yield! field "app" e.App
          yield! field "repository" e.Repository
          yield! field "tech" e.Tech
          yield! field "kind" e.AppKind
          yield! field "tier" e.Tier
          yield! field "lifecycle" e.Lifecycle
          if e.Kind = Type then yield "annotated: " + (if e.Annotated then "yes" else "no")
          yield $"links out: {counts summary.Out}"
          yield $"links in: {counts summary.In}"
          if full then
              if not e.Constructors.IsEmpty then
                  yield "constructors:"
                  yield! e.Constructors |> List.map (fun ps -> "  (" + (ps |> List.map (fun p -> $"{p.Type} {p.Name}") |> String.concat ", ") + ")")
              if not e.Members.IsEmpty then
                  yield "members:"
                  yield! e.Members |> List.map memberLine
              if not summary.Out.IsEmpty then
                  yield "out:"
                  yield! neighbourLines "->" summary.Out
              if not summary.In.IsEmpty then
                  yield "in:"
                  yield! neighbourLines "<-" summary.In ]
        |> String.concat "\n"

    /// `<root> down → N apps, M teams`, the apps by hop (`id  name  owner`), then the teams with their apps.
    let renderImpact (i: Impact) : string =
        let owner (e: Entity) = if e.Owner = "" then "(unknown)" else e.Owner
        let hops = i.Affected |> List.map (_.Hop) |> List.distinct |> List.sort
        let label (l: Link) = if l.Label = "" then "" else $" \"{l.Label}\""
        let header = $"{i.Root.Name} down → {i.Affected.Length} apps, {i.Teams.Length} teams"
        let body =
            [ for h in hops do
                yield $"hop {h}:"
                for a in i.Affected do
                    if a.Hop = h then
                        let e = a.Entity
                        match a.Queue with
                        | Some q -> yield $"  {e.Id}  {e.Name}  {owner e}  consumes {q.Name}{label a.Link} from {a.Needs.Name}"
                        | None -> yield $"  {e.Id}  {e.Name}  {owner e}  needs {a.Needs.Name}{label a.Link}" ]
        let teams =
            if i.Teams.IsEmpty then []
            else "teams:" :: (i.Teams |> List.map (fun (o, apps) -> "  " + o + ": " + String.concat ", " apps))
        header :: (if i.Affected.IsEmpty then [ "  (nothing depends on it)" ] else body) @ teams |> String.concat "\n"

    // ------------------------------------------------------------------------------------------ json

    module private Json =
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
              yield! optional "summary" e.Summary
              if not e.Responsibilities.IsEmpty then "responsibilities", Json.strings e.Responsibilities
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
              yield! optional "protocol" l.Protocol ]

    /// `find` result: `{ total, offset, hits: [entity] }`.
    let findJson (hits: Entity list) (total: int) (offset: int) : string =
        Json.record [ "total", Json.int total; "offset", Json.int offset; "hits", hits |> Json.array (entityJson false) ]
        |> Serializer.toJson

    /// `neighbours` result: the root and the tree of branches, each with its link, way (`out`/`in`) and entity.
    let neighboursJson (tree: Tree) : string =
        let rec branch (b: Branch) =
            Json.record
                [ "way", Json.str (if b.Way = Out then "out" else "in")
                  "link", linkJson b.Link
                  "entity", entityJson false b.Entity
                  if not b.Children.IsEmpty then "children", b.Children |> Json.array branch ]
        Json.record [ "root", entityJson false tree.Root; "branches", tree.Branches |> Json.array branch ]
        |> Serializer.toJson

    /// `get` result: the entity, its link counts and (with `full`) the members, constructors and depth 1 neighbours.
    let getJson (e: Entity) (summary: LinkSummary) (full: bool) : string =
        let count (xs: (Link * Entity) list) =
            xs |> List.countBy (fun (l, _) -> l.Kind) |> List.sortBy (fun (k, _) -> LinkKind.rank k)
            |> List.map (fun (k, n) -> LinkKind.name k, Json.int n) |> Json.record
        let neighbour (l: Link, o: Entity) = Json.record [ "link", linkJson l; "entity", entityJson false o ]
        Json.record
            [ "entity", entityJson full e
              "linksOut", count summary.Out
              "linksIn", count summary.In
              if full then
                  "out", summary.Out |> Json.array neighbour
                  "in", summary.In |> Json.array neighbour ]
        |> Serializer.toJson

    /// `impact` result: the root, the affected apps with their hop, and the teams with their apps.
    let impactJson (i: Impact) : string =
        Json.record
            [ "root", entityJson false i.Root
              "apps", i.Affected |> Json.array (fun a ->
                  Json.record
                      [ "hop", Json.int a.Hop
                        "entity", entityJson false a.Entity
                        "needs", Json.str a.Needs.Id
                        "label", Json.str a.Link.Label
                        match a.Queue with
                        | Some q -> "queue", Json.str q.Id
                        | None -> () ])
              "teams", i.Teams |> Json.array (fun (o, apps) -> Json.record [ "owner", Json.str o; "apps", Json.strings apps ]) ]
        |> Serializer.toJson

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
                  "line", Json.int n.Line ]
        let edge (e: TypeEdge) =
            Json.record [ "from", Json.str e.From; "to", Json.str e.To; "inherits", JsonValue.Boolean e.Inherits ]
        Json.record [ "app", Json.str tg.App; "nodes", tg.Nodes |> Json.array node; "edges", tg.Edges |> Json.array edge ]

    let private typeGraphOfJson (v: JsonValue) : TypeGraph =
        { App = Json.getStr "app" v
          Nodes =
              Json.items "nodes" v
              |> List.map (fun n ->
                  { Key = Json.getStr "key" n; Name = Json.getStr "name" n; Source = Json.getStr "source" n
                    Abstract = Json.getBool "abstract" n; Line = Json.getInt "line" n })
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
