namespace Haya.Core

/// The site as data (ADR033): a route table `path -> Page` built from an `Index.Index`. No html and no json here; `SiteHtml` and
/// `SiteJson` turn a page into either. Paths are relative to the site root and always end in `index.html`. Pure and free of
/// reflection so it compiles under Fable; every list is in a fixed order so the .NET and Bun output are identical.
module SiteModel =

    /// A named thing and the page for it. `Path` is "" when it has no page.
    type Ref = { Name: string; Path: string }

    /// What an app says about itself, with the pages of what it points at. Empty values are empty strings.
    type AppInfo =
        { Name: string
          Path: string
          Summary: string
          System: string
          SystemPath: string
          Owner: string
          OwnerPath: string
          Tech: string
          Kind: string
          Tier: string
          Lifecycle: string
          Repository: string
          Tags: string list
          /// Size and complexity over the app's types (ADR038); None when not measured.
          Totals: Analysis.CodeTotals option }

    /// Something an app or system uses or is used by. `Kind` is `app`, `system`, `user` or `owner`. `Count` is the number of
    /// app level collaborations behind a system level entry (0 on an app).
    type Connection =
        { Name: string
          Kind: string
          System: string
          Label: string
          Count: int
          Path: string }

    /// An annotated component (class) of an app, with the file it is in ("" when unknown) and a link to that file in the app's
    /// repository ("" when the repository or the file is unknown, or the type is from a compiled reference).
    type ComponentRef = { Name: string; Source: string; Url: string }

    /// One measured class of an app (ADR038): the class and its own size and complexity.
    type ClassMetricsRow = { Class: ComponentRef; Metrics: Analysis.CodeMetrics; ExplorerLink: string }

    /// A responsibility of an app (a row of its CRC) and the components that carry it.
    type ResponsibilityRow = { Description: string; Components: ComponentRef list }

    /// A collaborator of an app (a row of its CRC): one per thing collaborated with, and the components that declare it. `Path` is
    /// the page of the app or system it is when the index has one; `Tech` and `Description` are the collaborator's own, "" when
    /// the index has none.
    type CollaboratorRow =
        { Name: string
          Path: string
          Tech: string
          Description: string
          Components: ComponentRef list }

    type Counts =
        { Owners: int
          Systems: int
          Apps: int
          Types: int
          Capabilities: int
          /// All the measured code of the systems (a type reached by apps of two systems counts once per system) and the unplaced
          /// code (ADR038); None when nothing was measured.
          Code: Analysis.CodeTotals option
          /// The measured types of shared projects that no app reaches; None when there are none.
          Unplaced: Analysis.CodeTotals option }

    /// An app that provides a capability. `Path` is "" when the app has no page.
    type CapabilityApp = { Name: string; Path: string; System: string }

    /// A responsibility of any app, once per distinct text: its row id (a slug of the text, unique on the page, used as the
    /// url fragment of a search hit), the apps that provide it and the components that carry it.
    type CapabilityRow = { Id: string; Text: string; Path: string; Apps: CapabilityApp list; Components: ComponentRef list }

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

    /// The page of one capability: its row, a flow for each app that provides it, and the classes that are `Important` for it
    /// (ADR045; `Noteworthy`, sorted by name and source).
    type CapabilityPage = { Row: CapabilityRow; Flows: CapabilityFlow list; Noteworthy: ComponentRef list }

    type OwnerRow = { Name: string; Path: string; Apps: int; Types: int; Systems: Ref list }

    type OwnerDetail = { Name: string; Path: string; Types: int; Systems: Ref list; Apps: AppInfo list }

    type SystemRow =
        { Name: string
          Path: string
          Summary: string
          Apps: int
          Owners: Ref list
          /// Size and complexity over the types of its apps (ADR038); None when not measured.
          Totals: Analysis.CodeTotals option }

    type SystemDetail =
        { Name: string
          Path: string
          Summary: string
          Owner: string
          OwnerPath: string
          Types: int
          Apps: AppInfo list
          Owners: Ref list
          Uses: Connection list
          UsedBy: Connection list
          /// Size and complexity over the types of its apps (ADR038); None when not measured.
          Totals: Analysis.CodeTotals option }

    type AppDetail =
        { App: AppInfo
          Types: int
          Responsibilities: ResponsibilityRow list
          Collaborators: CollaboratorRow list
          Uses: Connection list
          UsedBy: Connection list
          /// Where the explorer opens on this app (a path with a hash, ADR019).
          ExplorerLink: string
          /// Size and complexity over the app's types (ADR038); None when not measured.
          Totals: Analysis.CodeTotals option
          /// The app's measured annotated classes, the most cognitively complex first; empty when none was measured.
          Classes: ClassMetricsRow list }

    type Page =
        | Overview of Counts
        | OwnerList of OwnerRow list
        | OwnerDetail of OwnerDetail
        /// The systems and the unplaced code (ADR038), None when there is none.
        | SystemList of SystemRow list * Analysis.CodeTotals option
        | SystemDetail of SystemDetail
        | AppDetail of AppDetail
        | Capabilities of CapabilityRow list
        | CapabilityDetail of CapabilityPage
        | Explorer

    type Route = { Path: string; Page: Page }

    [<Literal>]
    let OverviewPath = "index.html"

    [<Literal>]
    let OwnersPath = "owners/index.html"

    [<Literal>]
    let SystemsPath = "systems/index.html"

    [<Literal>]
    let CapabilitiesPath = "capabilities/index.html"

    [<Literal>]
    let ExplorerPath = "explorer/index.html"
    /// The catalogs the overview offers for download (written by `Site.filesOfPersisted`).
    let BackstageCatalogPath = "catalog/backstage.yaml"
    let DatadogCatalogPath = "catalog/datadog.yaml"
    let LikeC4ModelPath = "catalog/model.c4"

    let pathOf (page: Page) : string =
        match page with
        | Overview _ -> OverviewPath
        | OwnerList _ -> OwnersPath
        | OwnerDetail o -> o.Path
        | SystemList _ -> SystemsPath
        | SystemDetail s -> s.Path
        | AppDetail a -> a.App.Path
        | Capabilities _ -> CapabilitiesPath
        | CapabilityDetail c -> c.Row.Path
        | Explorer -> ExplorerPath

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

    // ------------------------------------------------------------------------------------------ building

    let private lower (s: string) = s.Trim().ToLowerInvariant()

    /// The pages of the owners, systems and apps of an index.
    type private Paths =
        { Owner: Map<string, string>
          /// By system name.
          System: Map<string, string>
          /// By entity id.
          SystemById: Map<string, string>
          /// By entity id.
          App: Map<string, string> }

    let private pathsOf (index: Index.Index) (owners: Query.OwnerInfo list) : Paths =
        let systems = index.Entities |> List.filter (fun e -> e.Kind = Index.System)
        let systemSlugs = slugs (systems |> List.map (fun e -> e.Id, e.Name))
        let systemPathOf (e: Index.Entity) = "systems/" + systemSlugs[e.Id] + "/index.html"
        let ownerSlugs = slugs (owners |> List.map (fun o -> o.Name, o.Name))
        let apps = index.Entities |> List.filter (fun e -> e.Kind = Index.App)
        let systemSlugOf (name: string) =
            match systems |> List.tryFind (fun s -> s.Name = name) with
            | Some s -> systemSlugs[s.Id]
            | None -> "_"
        let appPaths =
            apps
            |> List.groupBy (fun a -> systemSlugOf a.System)
            |> List.collect (fun (systemSlug, inSystem) ->
                let appSlugs = slugs (inSystem |> List.map (fun a -> a.Id, a.Name))
                inSystem |> List.map (fun a -> a.Id, "apps/" + systemSlug + "/" + appSlugs[a.Id] + "/index.html"))
        { Owner = owners |> List.map (fun o -> lower o.Name, "owners/" + ownerSlugs[o.Name] + "/index.html") |> Map.ofList
          System =
            systems |> List.rev |> List.map (fun e -> e.Name, systemPathOf e) |> Map.ofList
          SystemById = systems |> List.map (fun e -> e.Id, systemPathOf e) |> Map.ofList
          App = Map.ofList appPaths }

    let private pathIn (m: Map<string, string>) (key: string) = Map.tryFind key m |> Option.defaultValue ""

    let private ownerRef (paths: Paths) (name: string) : Ref = { Name = name; Path = pathIn paths.Owner (lower name) }

    let private systemRef (paths: Paths) (name: string) : Ref = { Name = name; Path = pathIn paths.System name }

    let private appInfo (paths: Paths) (e: Index.Entity) : AppInfo =
        { Name = e.Name
          Path = pathIn paths.App e.Id
          Summary = e.Summary
          System = e.System
          SystemPath = pathIn paths.System e.System
          Owner = e.Owner
          OwnerPath = (if e.Owner.Trim() = "" then "" else pathIn paths.Owner (lower e.Owner))
          Tech = e.Tech
          Kind = e.AppKind
          Tier = e.Tier
          Lifecycle = e.Lifecycle
          Repository = e.Repository
          Tags = e.Tags
          Totals = e.Totals }

    let private connectionOf (paths: Paths) (link: Index.Link) (e: Index.Entity) : Connection =
        let path =
            match e.Kind with
            | Index.App -> pathIn paths.App e.Id
            | Index.System -> pathIn paths.SystemById e.Id
            | _ -> ""
        { Name = e.Name; Kind = Index.EntityKind.name e.Kind; System = e.System; Label = link.Label; Count = 0; Path = path }

    let private rollupConnection (paths: Paths) (r: Query.Rollup) : Connection =
        let path =
            match r.Other.Kind with
            | "app" -> pathIn paths.App r.Other.Id
            | "system" -> pathIn paths.SystemById r.Other.Id
            | "owner" -> pathIn paths.Owner (lower r.Other.Name)
            | _ -> ""
        { Name = r.Other.Name; Kind = r.Other.Kind; System = r.Other.System; Label = ""; Count = r.Count; Path = path }

    let private systemsOfOwner (paths: Paths) (o: Query.OwnerInfo) = o.Systems |> List.map (systemRef paths)

    /// The explorer opened on an app: shown and selected (ADR019).
    let private explorerLink (e: Index.Entity) =
        let id = if e.Id.StartsWith "app:" then e.Id.Substring 4 else e.Id
        let v = System.Uri.EscapeDataString id
        ExplorerPath + "#show=" + v + "&select=" + v

    /// The explorer opened on a class of an app: the app's classes shown and the class selected (ADR019). The class's id is the
    /// graph's: the app's id, `__` and the class name as a diagram id, with `_2`, `_3` for classes of the same name in other files.
    let private classExplorerLink (app: Index.Entity) (siblings: Index.Entity list) (c: Index.Entity) =
        let appId = if app.Id.StartsWith "app:" then app.Id.Substring 4 else app.Id
        let before =
            siblings |> List.map (fun t -> t.Name, t.Source) |> List.sort
            |> List.takeWhile (fun x -> x <> (c.Name, c.Source)) |> List.filter (fun (n, _) -> n = c.Name) |> List.length
        let id = appId + "__" + Naming.mermaidId c.Name + (if before = 0 then "" else "_" + string (before + 1))
        let v (x: string) = System.Uri.EscapeDataString x
        ExplorerPath + "#show=" + v appId + "&classes=" + v appId + "&select=" + v id

    let private componentsIn (index: Index.Index) (app: Index.Entity) : Index.Entity list =
        index.Entities
        |> List.filter (fun t -> t.Kind = Index.Type && t.Annotated && t.App = app.Name && t.System = app.System)
        |> List.sortBy (fun t -> t.Name, t.Id)

    /// A link to a source file on GitHub (or any host with the same `blob/HEAD/path#Lnn` scheme). The repository is a url, or an
    /// `owner/name` slug, which is taken to be on github.com. The source is relative to the analysed root, so the link is right
    /// when that root is the repository root.
    let internal sourceUrl (repository: string) (source: string) (line: int) : string =
        let repo = repository.Trim().TrimEnd('/')
        let repo = if repo.EndsWith ".git" then repo.Substring(0, repo.Length - 4) else repo
        let isUrl = RepositorySettings.isUrl repo
        let isSlug = RepositorySettings.isSlug repo
        if repo = "" || source = "" || source.Contains "::" || not (isUrl || isSlug) then ""
        else
            // a slug only reaches here from a describe file written before ADR037, which resolves slugs when it is made
            let root = if isSlug then RepositorySettings.defaultBaseUrl + "/" + repo else repo
            root + "/blob/HEAD/" + source.Replace('\\', '/').TrimStart('/') + (if line > 0 then "#L" + string line else "")

    let private componentRef (t: Index.Entity) : ComponentRef = { Name = t.Name; Source = t.Source; Url = sourceUrl t.Repository t.Source t.Line }

    /// The responsibilities of an app in the order of its CRC (the app's own list), one row per description, with the components
    /// that carry it.
    let private responsibilitiesOf (components: Index.Entity list) (app: Index.Entity) : ResponsibilityRow list =
        app.Responsibilities
        |> List.distinct
        |> List.map (fun d ->
            { Description = d
              Components = components |> List.filter (fun t -> List.contains d t.Responsibilities) |> List.map componentRef })

    /// A user says what it is before its description, as in the CRC (a person says nothing).
    let private collaboratorDescription (e: Index.Entity) =
        let kind =
            if e.Kind <> Index.User then ""
            else (match e.AppKind with "Agent" -> "[AI agent]" | "MobileApp" -> "[Mobile app]" | _ -> "")
        if kind = "" then e.Summary elif e.Summary = "" then kind else kind + " " + e.Summary

    /// One row per entity the components collaborate with, by name, with the components that declare it.
    let private collaboratorsOf (index: Index.Index) (paths: Paths) (components: Index.Entity list) : CollaboratorRow list =
        components
        |> List.collect (fun t ->
            (Index.links index t.Id).Out
            |> List.filter (fun (l, _) -> l.Kind = Index.Collaborates)
            |> List.map (fun (_, e) -> e, t))
        |> List.groupBy (fun (e, _) -> e.Id)
        |> List.map (fun (_, xs) ->
            let e = fst (List.head xs)
            let conn = connectionOf paths { From = ""; To = ""; Kind = Index.Collaborates; Label = ""; Via = []; Direction = ""; Interaction = ""; Protocol = ""; Responsibilities = [] } e
            { Name = e.Name
              Path = conn.Path
              Tech = e.Tech
              Description = collaboratorDescription e
              Components = xs |> List.map (snd >> componentRef) |> List.distinct })
        |> List.sortBy (fun r -> r.Name.ToLowerInvariant(), r.Name)

    /// The responsibilities of every app, one row per distinct text (trimmed, compared ignoring case; the first spelling in app
    /// name order is shown), with the apps (by name, system, id) that provide it and the components (by name, source) that carry
    /// it, rows by text. `rows` is each app with its `responsibilitiesOf` rows.
    let private capabilitiesOf (paths: Paths) (rows: (Index.Entity * ResponsibilityRow list) list) : CapabilityRow list =
        let grouped =
            rows
            |> List.sortBy (fun (a, _) -> a.Name, a.System, a.Id)
            |> List.collect (fun (a, rs) -> rs |> List.map (fun r -> r.Description.Trim().ToLowerInvariant(), r.Description.Trim(), a, r))
            |> List.filter (fun (key, _, _, _) -> key <> "")
            |> List.groupBy (fun (key, _, _, _) -> key)
            |> List.sortBy fst
        // a text with no letters or digits has no slug of its own: "capability"
        let hasSlug (key: string) = key |> Seq.exists (fun c -> (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
        let ids = slugs (grouped |> List.map (fun (key, _) -> key, (if hasSlug key then key else "capability")))
        grouped
        |> List.map (fun (key, xs) ->
            let _, text, _, _ = List.head xs
            { Id = ids.[key]
              Text = text
              Path = "capabilities/" + ids.[key] + "/index.html"
              Apps =
                xs
                |> List.map (fun (_, _, a, _) -> a)
                |> List.distinctBy (fun a -> a.Id)
                |> List.map (fun a -> a.Id, a.Name, a.System)
                |> List.sortBy (fun (id, name, system) -> name, system, id)
                |> List.map (fun (id, name, system) -> { CapabilityApp.Name = name; Path = pathIn paths.App id; System = system })
              Components =
                xs
                |> List.collect (fun (_, _, _, r) -> r.Components)
                |> List.distinct
                |> List.sortBy (fun c -> c.Name, c.Source) })

    // ------------------------------------------------------------------------------------------ capability flows

    /// Breadth first over `step` from `starts`: each reached id with its depth and the hop that led to it (the id it came from and
    /// the unannotated types between), None for a start. The first of several ways in, in id order, wins, so the result is the same
    /// on both stacks.
    let private walk (step: string -> (Index.Link * string) list) (starts: string list) : Map<string, int * (string * string list) option> =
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

    let private viaLabel (via: string list) = if via.IsEmpty then "" else "via " + String.concat ", " via

    /// How far a flow follows calls from app to app.
    let private maxAppHops = 6

    /// The flow of a capability in one app (`app`, shown as `shown`), followed across apps and systems: a collaborator that the
    /// classes call and that is an app, a system or a queue or topic other apps consume from continues in the classes of the
    /// apps that it reaches (ADR043). `carriers` are the app's classes that carry the capability.
    let private flowOf (index: Index.Index) (paths: Paths) (apps: Index.Entity list) (key: string) (app: Index.Entity) (shown: CapabilityApp) (carriers: Index.Entity list) : CapabilityFlow =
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
            let conn = connectionOf paths l e
            { Id = prefix + e.Id; Column = column; Kind = kind; Name = e.Name
              Detail = (if e.Tech <> "" then e.Tech elif e.System <> "" then e.System else ""); Path = conn.Path; App = ""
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

    /// Every page of the site, in a fixed order: overview, owners, systems, apps, capabilities, explorer.
    let build (index: Index.Index) : Route list =
        // an owner with no apps of its own (named only on an external system) gets no page; it stays as plain text
        let owners = Query.owners index |> List.filter (fun o -> not o.Apps.IsEmpty)
        let paths = pathsOf index owners
        let systems = index.Entities |> List.filter (fun e -> e.Kind = Index.System) |> List.sortBy (fun e -> e.Name, e.Id)
        let apps = index.Entities |> List.filter (fun e -> e.Kind = Index.App) |> List.sortBy (fun e -> e.System, e.Name, e.Id)
        let typeCount = index.Entities |> List.filter (fun e -> e.Kind = Index.Type) |> List.length

        let responsibilityRows = apps |> List.map (fun a -> a, responsibilitiesOf (componentsIn index a) a)
        let capabilities = capabilitiesOf paths responsibilityRows
        let capabilityPages =
            [ for c in capabilities ->
                let key = lower c.Text
                let flows =
                    [ for (a, _) in responsibilityRows do
                        let carriers = componentsIn index a |> List.filter (fun t -> t.Responsibilities |> List.exists (fun d -> lower d = key))
                        if not carriers.IsEmpty then
                            yield flowOf index paths apps key a { Name = a.Name; Path = pathIn paths.App a.Id; System = a.System } carriers ]
                let noteworthy =
                    apps
                    |> List.collect (componentsIn index)
                    |> List.filter (fun t -> t.NoteworthyFor |> List.exists (fun d -> lower d = key))
                    |> List.map componentRef
                    |> List.distinct
                    |> List.sortBy (fun c -> c.Name, c.Source)
                CapabilityDetail { Row = c; Flows = flows; Noteworthy = noteworthy } ]

        let overview =
            let measured =
                (systems |> List.choose (fun s -> s.Totals)) @ Option.toList index.Unplaced
                |> List.fold Analysis.Totals.combine Analysis.Totals.empty
                |> Analysis.Totals.nonEmpty
            Overview
                { Owners = owners.Length; Systems = systems.Length; Apps = apps.Length; Types = typeCount
                  Capabilities = capabilities.Length
                  Code = measured
                  Unplaced = index.Unplaced |> Option.filter (fun t -> t.Types > 0) }

        let ownerList =
            OwnerList
                [ for o in owners ->
                    { Name = o.Name; Path = pathIn paths.Owner (lower o.Name); Apps = o.Apps.Length; Types = o.Types
                      Systems = systemsOfOwner paths o } ]

        let ownerDetails =
            [ for o in owners ->
                OwnerDetail
                    { Name = o.Name; Path = pathIn paths.Owner (lower o.Name); Types = o.Types
                      Systems = systemsOfOwner paths o; Apps = o.Apps |> List.map (appInfo paths) } ]

        let showOf (e: Index.Entity) = Query.show index (Resolve.refOfEntity e)

        let systemRows, systemDetails =
            systems
            |> List.map (fun s ->
                let show = showOf s
                let appsIn = apps |> List.filter (fun a -> a.System = s.Name)
                let ownerNames = match show with Some x -> x.Owners | None -> []
                let owners = ownerNames |> List.map (ownerRef paths)
                let path = pathIn paths.SystemById s.Id
                let row : SystemRow = { Name = s.Name; Path = path; Summary = s.Summary; Apps = appsIn.Length; Owners = owners; Totals = s.Totals }
                let detail : SystemDetail =
                    { Name = s.Name; Path = path; Summary = s.Summary; Owner = s.Owner
                      OwnerPath = (if s.Owner.Trim() = "" then "" else pathIn paths.Owner (lower s.Owner))
                      Types = (match show with Some x -> x.TypeCount | None -> 0)
                      Apps = appsIn |> List.map (appInfo paths)
                      Owners = owners
                      Uses = (match show with Some x -> x.UsesRollup |> List.map (rollupConnection paths) | None -> [])
                      UsedBy = (match show with Some x -> x.UsedByRollup |> List.map (rollupConnection paths) | None -> [])
                      Totals = s.Totals }
                row, SystemDetail detail)
            |> List.unzip

        let appDetails =
            [ for (a, responsibilities) in responsibilityRows ->
                let show = showOf a
                let uses, usedBy, types =
                    match show with
                    | Some x ->
                        x.Uses |> List.map (fun (l, e) -> connectionOf paths l e),
                        x.UsedBy |> List.map (fun (l, e) -> connectionOf paths l e),
                        x.TypeCount
                    | None -> [], [], 0
                let components = componentsIn index a
                AppDetail
                    { App = appInfo paths a; Types = types
                      Responsibilities = responsibilities
                      Collaborators = collaboratorsOf index paths components
                      Uses = uses; UsedBy = usedBy; ExplorerLink = explorerLink a; Totals = a.Totals
                      Classes =
                        components
                        |> List.choose (fun c -> c.Metrics |> Option.map (fun m -> { Class = componentRef c; Metrics = m; ExplorerLink = classExplorerLink a components c }))
                        |> List.sortBy (fun r -> -r.Metrics.CogC, r.Class.Name) } ]

        [ overview; ownerList ]
        @ ownerDetails
        @ [ SystemList (systemRows, index.Unplaced |> Option.filter (fun t -> t.Types > 0)) ]
        @ systemDetails
        @ appDetails
        @ [ Capabilities capabilities ]
        @ capabilityPages
        @ [ Explorer ]
        |> List.map (fun p -> { Path = pathOf p; Page = p })
