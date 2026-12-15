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
    type ResponsibilityRow = { Description: string; Path: string; Components: ComponentRef list }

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

    type CapabilityApp = Flow.CapabilityApp
    type FlowNode = Flow.FlowNode
    type FlowEdge = Flow.FlowEdge
    type CapabilityFlow = Flow.CapabilityFlow

    let slug (name: string) : string = Flow.slug name

    let slugs (items: (string * string) list) : Map<string, string> = Flow.slugs items

    let private lower (s: string) = Flow.lower s

    let private componentsIn (index: Index.Index) (app: Index.Entity) = Flow.componentsIn index app

    /// A responsibility of any app, once per distinct text: its row id (a slug of the text, unique on the page, used as the
    /// url fragment of a search hit), the apps that provide it and the components that carry it.
    type CapabilityRow = { Id: string; Text: string; Path: string; Apps: CapabilityApp list; Components: ComponentRef list }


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
              Path = ""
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
                |> List.map (fun (id, name, system) -> { CapabilityApp.Name = name; Path = pathIn paths.App id; System = system; SystemPath = pathIn paths.System system })
              Components =
                xs
                |> List.collect (fun (_, _, _, r) -> r.Components)
                |> List.distinct
                |> List.sortBy (fun c -> c.Name, c.Source) })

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
        // each responsibility links to the page of its capability
        let capabilityPath = capabilities |> List.map (fun c -> lower (c.Text.Trim()), c.Path) |> Map.ofList
        let responsibilityRows =
            responsibilityRows
            |> List.map (fun (a, rs) -> a, rs |> List.map (fun r -> { r with Path = pathIn capabilityPath (lower (r.Description.Trim())) }))
        let flowsByKey =
            Flow.capabilitiesWith (fun a -> pathIn paths.App a.Id) (fun l e -> (connectionOf paths l e).Path) index
            |> List.map (fun c -> c.Key, c.Flows)
            |> Map.ofList
        let capabilityPages =
            [ for c in capabilities ->
                let key = lower c.Text
                let flows = flowsByKey |> Map.tryFind key |> Option.defaultValue []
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
