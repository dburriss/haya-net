namespace Haya.Core

/// The flow of a capability through the classes, apps and systems that provide and reach it (ADR018, ADR043, ADR045), derived
/// from an `Index.Index`. Shared by the site and the LikeC4 output. Pure and Fable-safe; every list is in a fixed order.
module Flow =

    /// An app that provides a capability. `Path` is "" when the app has no page.
    type CapabilityApp = { Name: string; Path: string; System: string; SystemPath: string }

    /// A node of a capability's flow, left to right by `Column` (0 is the left edge). `Kind` is `caller` (a collaborator that calls
    /// in), `class` (an annotated class on the way), `carrier` (a class that carries the capability) or `callee` (a collaborator
    /// that is called). `App` is the app a class is in ("" for a collaborator). `Detail` is a second line (a class's file, a collaborator's technology or system); `Path` the page of the
    /// app or system a collaborator names, "" when there is none.
    /// `System` is the system the node is in ("" for none) and `Entity` what it is: `class`, or for a collaborator `app`, `system` or
    /// `user`; the page draws a system as a boundary round its apps and opens an app to its classes.
    type FlowNode = { Id: string; Column: int; Kind: string; Name: string; Detail: string; Path: string; App: string; System: string; Entity: string }

    /// A call from one node to the next. `Label` is what the collaboration carries, or the unannotated types between two classes
    /// (`via A, B`); `Event` when it goes through events (ADR030), which are drawn dashed. `Responsibilities` are the texts the
    /// collaboration names (ADR045), as written; empty for a link that names none.
    type FlowEdge = { From: string; To: string; Label: string; Event: bool; Responsibilities: string list }

    /// How a capability is reached and what it calls, in one app: the collaborators that call into the classes that reach it, and
    /// the collaborators the classes it reaches call (ADR018 call graph). `CallGraph` is false when the index holds no
    /// dependencies between classes (built without `members`), when only the carriers' own collaborators are shown.
    type CapabilityFlow = { App: CapabilityApp; Nodes: FlowNode list; Edges: FlowEdge list; CallGraph: bool }

    // ------------------------------------------------------------------------------------------ slugs

    /// A name as a url segment: lowercase ascii letters and digits, runs of anything else become one `-`. "x" when nothing is left.
    let slug (name: string) : string =
        let mapped =
            name.Trim().ToLowerInvariant()
            |> Seq.map (fun c -> if (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') then string c else "-")
            |> String.concat ""
        let parts = mapped.Split('-') |> Array.filter (fun p -> p <> "")
        if parts.Length = 0 then "x" else String.concat "-" parts

    /// A slug for each `(key, name)`: in name then key order, the first takes the plain slug and the next that slug alike
    /// get `-2`, `-3`, ... (never one already taken), so the result does not depend on the order of the input.
    let slugs (items: (string * string) list) : Map<string, string> =
        let _, assigned =
            items
            |> List.sortBy (fun (key, name) -> name, key)
            |> List.fold
                (fun (used: Set<string>, acc: Map<string, string>) (key, name) ->
                    let plain = slug name
                    let rec pick n =
                        let candidate = if n = 1 then plain else plain + "-" + string n
                        if used.Contains candidate then pick (n + 1) else candidate
                    let chosen = pick 1
                    used.Add chosen, acc.Add(key, chosen))
                ((Set.empty: Set<string>), (Map.empty: Map<string, string>))
        assigned

    let lower (s: string) = s.Trim().ToLowerInvariant()


    /// The annotated classes of an app, by name.
    let componentsIn (index: Index.Index) (app: Index.Entity) : Index.Entity list =
        index.Entities
        |> List.filter (fun t -> t.Kind = Index.Type && t.Annotated && t.App = app.Name && t.System = app.System)
        |> List.sortBy (fun t -> t.Name, t.Id)

    // ------------------------------------------------------------------------------------------ capability flows

    /// Breadth first over `step` from `starts`: each reached id with its depth and the hop that led to it (the id it came from and
    /// the unannotated types between), None for a start. The first of several ways in, in id order, wins, so the result is the same
    /// on both stacks.
    let walk (step: string -> (Index.Link * string) list) (starts: string list) : Map<string, int * (string * string list) option> =
        let rec go (frontier: string list) (seen: Map<string, int * (string * string list) option>) (depth: int) =
            let fresh =
                frontier
                |> List.collect (fun id -> step id |> List.map (fun (l, other) -> other, (id, l.Via)))
                |> List.filter (fun (other, _) -> not (seen.ContainsKey other))
                |> List.sortBy (fun (other, (from, _)) -> other, from)
                |> List.distinctBy fst
            if fresh.IsEmpty then seen
            else go (fresh |> List.map fst) (fresh |> List.fold (fun m (other, hop) -> Map.add other (depth + 1, Some hop) m) seen) (depth + 1)
        go (List.sort starts) (starts |> List.map (fun id -> id, (0, None)) |> Map.ofList) 0

    let viaLabel (via: string list) = if via.IsEmpty then "" else "via " + String.concat ", " via

    /// How far a flow follows calls from app to app.
    let maxAppHops = 6

    /// The flow of a capability in one app (`app`, shown as `shown`), followed across apps and systems: a collaborator that the
    /// classes call and that is an app, a system or a queue or topic other apps consume from continues in the classes of the
    /// apps that it reaches (ADR043). `carriers` are the app's classes that carry the capability.
    let flowOf (index: Index.Index) (nodePath: Index.Link -> Index.Entity -> string) (apps: Index.Entity list) (key: string) (app: Index.Entity) (shown: CapabilityApp) (carriers: Index.Entity list) : CapabilityFlow =
        let hasUses = index.Links |> List.exists (fun l -> l.Kind = Index.Uses)
        let usesOf (m: Map<string, Index.Link list>) (id: string) (other: Index.Link -> string) =
            Map.tryFind id m |> Option.defaultValue [] |> List.filter (fun l -> l.Kind = Index.Uses) |> List.map (fun l -> l, other l)
        let carrierIds = carriers |> List.map (_.Id)
        let collaborations (id: string) (direction: string) =
            (Index.links index id).Out
            |> List.filter (fun (l, _) -> l.Kind = Index.Collaborates && l.Direction = direction)
            |> List.sortBy (fun (l, e) -> e.Id, l.Label)
        // an upstream link is taken only for a capability in its list; one that names none is not drawn (ADR045)
        let upstreamFor (keys: string list) (id: string) =
            collaborations id "upstream"
            |> List.filter (fun (l, _) -> l.Responsibilities |> List.exists (fun r -> List.contains (lower r) keys))
        // a downstream link is drawn only when it names responsibilities (ADR045)
        let downstreamOf (id: string) =
            collaborations id "downstream" |> List.filter (fun (l, _) -> not l.Responsibilities.IsEmpty)
        let rec chain (seen: Map<string, int * (string * string list) option>) (id: string) : (string * (string * string list)) list =
            match Map.tryFind id seen with
            | Some (_, Some (parent, via)) -> (id, (parent, via)) :: chain seen parent
            | _ -> []
        // the classes of a walk that have a collaboration in `direction`
        let ends (seen: Map<string, int * (string * string list) option>) (links: string -> (Index.Link * Index.Entity) list) =
            seen |> Map.toList |> List.map fst |> List.filter (fun id -> not (links id).IsEmpty)
        let depthOf (seen: Map<string, int * (string * string list) option>) (id: string) = fst seen.[id]
        let classNode (column: int) (id: string) =
            Index.tryFind index id
            |> Option.map (fun e ->
                { Id = "c:" + id; Column = column; Kind = (if List.contains id carrierIds then "carrier" else "class")
                  Name = e.Name; Detail = e.Source; Path = ""; App = e.App; System = e.System; Entity = "class" })
        let collaboratorNode (prefix: string) (column: int) (kind: string) (e: Index.Entity) (l: Index.Link) =
            { Id = prefix + e.Id; Column = column; Kind = kind; Name = e.Name
              Detail = (if e.Tech <> "" then e.Tech elif e.System <> "" then e.System else ""); Path = nodePath l e; App = ""
              System = e.System; Entity = (match e.Kind with | Index.System -> "system" | Index.User -> "user" | _ -> "app") }

        // ---- incoming: the classes that reach a carrier, and the collaborators that call them
        let back = walk (fun id -> usesOf index.Incoming id (_.From)) carrierIds
        let entries = ends back (upstreamFor [ key ])
        let maxBack = entries |> List.map (depthOf back) |> List.fold max 0
        let backClasses = entries |> List.collect (fun e -> e :: (chain back e |> List.map (fun (_, (p, _)) -> p))) |> List.distinct
        let backColumn (id: string) = if List.contains id carrierIds then maxBack + 1 else maxBack - depthOf back id + 1
        let callerNodes, callerEdges =
            [ for id in entries do
                for (l, e) in upstreamFor [ key ] id ->
                    collaboratorNode "in:" 0 "caller" e l,
                    { From = "in:" + e.Id; To = "c:" + id; Label = l.Label; Event = l.Interaction <> ""; Responsibilities = l.Responsibilities } ]
            |> List.unzip
        let backNodes = backClasses |> List.choose (fun id -> classNode (backColumn id) id)
        let backEdges =
            entries |> List.collect (chain back)
            |> List.map (fun (id, (parent, via)) -> { From = "c:" + id; To = "c:" + parent; Label = viaLabel via; Event = false; Responsibilities = [] })

        // ---- outgoing: from `starts` forward, and on into the apps that the collaborators reach
        let rec downstream (visited: Set<string>) (hops: int) (starts: string list) (startColumn: int) : FlowNode list * FlowEdge list =
            let seen = walk (fun id -> usesOf index.Outgoing id (_.To)) starts
            let exits = ends seen downstreamOf
            let maxForward = exits |> List.map (depthOf seen) |> List.fold max 0
            let reached = exits |> List.collect (fun e -> e :: (chain seen e |> List.map (fun (_, (p, _)) -> p))) |> List.distinct
            let classes = (starts @ reached) |> List.distinct |> List.choose (fun id -> classNode (startColumn + depthOf seen id) id)
            let hops' =
                exits |> List.collect (chain seen)
                |> List.map (fun (id, (parent, via)) -> { From = "c:" + parent; To = "c:" + id; Label = viaLabel via; Event = false; Responsibilities = [] })
            let calleeColumn = startColumn + maxForward + 1
            let calls =
                [ for id in exits do
                    for (l, e) in downstreamOf id -> id, l, e ]
            let calleeNodes = calls |> List.map (fun (_, l, e) -> collaboratorNode "out:" calleeColumn "callee" e l)
            let calleeEdges = calls |> List.map (fun (id, l, e) -> { From = "c:" + id; To = "out:" + e.Id; Label = l.Label; Event = l.Interaction <> ""; Responsibilities = l.Responsibilities })
            // what the callee goes on to do: the classes of other apps that take this call. A downstream link that names responsibilities
            // goes to the classes of the called app that carry them; a text the called app does not carry enters no class. A queue or topic
            // continues in the classes that consume it and name the capability or the text on their upstream link (ADR045)
            let onward =
                if hops >= maxAppHops then []
                else
                    [ for e in calls |> List.map (fun (_, _, e) -> e) |> List.distinctBy (_.Id) do
                        let links = calls |> List.filter (fun (_, _, x) -> x.Id = e.Id) |> List.map (fun (_, l, _) -> l)
                        let named = links |> List.collect (_.Responsibilities) |> List.filter (fun r -> lower r <> "") |> List.distinctBy lower
                        let call = List.head links
                        for t in apps do
                            if not (visited.Contains t.Id) then
                                let direct = (e.Kind = Index.App && t.Id = e.Id) || (e.Kind = Index.System && t.System = e.Name)
                                let candidates = componentsIn index t
                                let explicitly =
                                    if not direct then []
                                    else
                                        candidates
                                        |> List.choose (fun c ->
                                            let hit = named |> List.filter (fun r -> c.Responsibilities |> List.exists (fun d -> lower d = lower r))
                                            if hit.IsEmpty then None else Some (c, call.Label, call.Interaction <> "", hit))
                                // a queue or topic is no app or system: the classes that consume it take the call when their own
                                // upstream list names the capability drawn or a text the call names
                                let consuming =
                                    if direct then []
                                    else
                                        let keys = key :: (named |> List.map lower)
                                        candidates
                                        |> List.choose (fun c ->
                                            upstreamFor keys c.Id
                                            |> List.tryFind (fun (_, far) -> far.Id = e.Id)
                                            |> Option.map (fun (l, _) -> c, l.Label, l.Interaction <> "", l.Responsibilities))
                                let taking = explicitly @ consuming
                                if not taking.IsEmpty then yield e, t, taking ]
            let onwardNodes, onwardEdges =
                onward
                |> List.map (fun (e, t, taking) ->
                    let ns, es = downstream (visited.Add t.Id) (hops + 1) (taking |> List.map (fun (c, _, _, _) -> c.Id)) (calleeColumn + 1)
                    let entering = taking |> List.map (fun (c, label, event, rs) -> { From = "out:" + e.Id; To = "c:" + c.Id; Label = label; Event = event; Responsibilities = rs })
                    ns, entering @ es)
                |> List.unzip
            classes @ calleeNodes @ List.concat onwardNodes, hops' @ calleeEdges @ List.concat onwardEdges

        let forwardNodes, forwardEdges = downstream (Set.singleton app.Id) 0 carrierIds (maxBack + 1)
        let nodes =
            (callerNodes @ backNodes @ forwardNodes)
            |> List.distinctBy (_.Id)
            |> List.sortBy (fun n -> n.Column, n.Kind, n.Name, n.Id)
        { App = shown; Nodes = nodes; Edges = (callerEdges @ backEdges @ forwardEdges) |> List.distinct; CallGraph = hasUses }

    /// A capability (a responsibility of any app, once per distinct text), in site order: its id (a slug of the key, unique),
    /// the first spelling of its `Text` in app name order, its `Key` (trimmed, lowercase), the apps that provide it with the classes
    /// that carry it (`Providers`, in app order: system, name, id) and a flow for each of them (`Flows`, same order).
    type CapabilityEntry =
        { Id: string
          Text: string
          Key: string
          Providers: (Index.Entity * Index.Entity list) list
          Flows: CapabilityFlow list }

    /// Every capability with its flows. `appPath` gives the page of a providing app and `nodePath` that of a collaborator node.
    let capabilitiesWith (appPath: Index.Entity -> string) (nodePath: Index.Link -> Index.Entity -> string) (index: Index.Index) : CapabilityEntry list =
        let apps = index.Entities |> List.filter (fun e -> e.Kind = Index.App) |> List.sortBy (fun e -> e.System, e.Name, e.Id)
        let grouped =
            apps
            |> List.sortBy (fun a -> a.Name, a.System, a.Id)
            |> List.collect (fun a -> a.Responsibilities |> List.distinct |> List.map (fun d -> d.Trim().ToLowerInvariant(), d.Trim()))
            |> List.filter (fun (key, _) -> key <> "")
            |> List.groupBy fst
            |> List.sortBy fst
        // a text with no letters or digits has no slug of its own: "capability"
        let hasSlug (key: string) = key |> Seq.exists (fun c -> (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
        let ids = slugs (grouped |> List.map (fun (key, _) -> key, (if hasSlug key then key else "capability")))
        grouped
        |> List.map (fun (key, xs) ->
            let providers =
                [ for a in apps do
                    let carriers = componentsIn index a |> List.filter (fun t -> t.Responsibilities |> List.exists (fun d -> lower d = key))
                    if not carriers.IsEmpty then yield a, carriers ]
            { Id = ids.[key]
              Text = snd (List.head xs)
              Key = key
              Providers = providers
              Flows =
                providers
                |> List.map (fun (a, carriers) -> flowOf index nodePath apps key a { Name = a.Name; Path = appPath a; System = a.System; SystemPath = "" } carriers) })

    /// Every capability with its flows, with no page paths.
    let capabilities (index: Index.Index) : CapabilityEntry list = capabilitiesWith (fun _ -> "") (fun _ _ -> "") index
