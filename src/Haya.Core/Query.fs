namespace Haya.Core

/// What the query verbs (`ls`, `show`, `uses`, `used-by`, `impact`, `find`) answer, as plain records so a renderer
/// (`QueryText`) has nothing left to decide. Pure over an `Index.Index` and free of reflection, so it compiles under Fable.
/// The `owner` and `repo` nouns are derived from the apps: there is no owner or repository entity, no new attribute and
/// nothing persisted.
module Query =

    let private lower (s: string) = s.Trim().ToLowerInvariant()

    let private same (a: string) (b: string) = lower a = lower b

    /// What an empty lifecycle or tier is called when counting by it.
    [<Literal>]
    let Unspecified = "unspecified"

    // ------------------------------------------------------------------------------------------ rows

    /// The direct connections of an app, counted over the links `uses` and `used-by` follow (ADR031): `Uses` the apps (and
    /// system nodes) it depends on, `UsedBy` those that depend on it, `Users` the people, mobile apps and agents (`[User]`)
    /// that use it. Users are never apps, so they are not in `UsedBy`; `UsedBy + Users` is the length of `app used-by`.
    type Connections = { Uses: int; UsedBy: int; Users: int }

    /// One line of `ls` and `find`: what a list shows about a system, app, owner, repo or type. Parts that do not apply are
    /// empty or 0. `Id` of an owner is its name; of a repo its normalised url (and `Name` the short `org/repo`). `Apps` and
    /// `Types` count what a system, app, owner or repo holds.
    type Row =
        { Kind: string
          Id: string
          Name: string
          Qualified: string
          Summary: string
          System: string
          App: string
          Owner: string
          Lifecycle: string
          Tier: string
          AppKind: string
          Tech: string
          Source: string
          Line: int
          Apps: int
          Types: int
          /// An app: its direct connections. None for a system, owner or type (they get no counts).
          Connections: Connections option
          /// An app listed with `Filters.Edges` (ADR032): the names `app uses` lists at depth 1, in name order. None otherwise.
          UsesNames: string list option
          /// An owner or repo: the systems it has apps in (an owner also systems it owns).
          Systems: string list
          /// An app or a system: the size and complexity of its code (ADR038), as the raw sums. None when not measured, and for
          /// owners and types.
          Totals: Analysis.CodeTotals option
          /// A type: the size and complexity of its own code (ADR038). None when not measured, and for everything else.
          Metrics: Analysis.CodeMetrics option }

    /// An owner, derived from the apps (and systems) that name it. `ByLifecycle` and `ByTier` count apps per value (they
    /// are not summed into one figure); an empty value counts as `unspecified`.
    type OwnerInfo =
        { Name: string
          Systems: string list
          Apps: Index.Entity list
          Types: int
          ByLifecycle: (string * int) list
          ByTier: (string * int) list }

    /// A repository, derived from the apps that name it (`Resolve.repoOfApp`). `Url` is the normalised url (or
    /// `Resolve.UnknownRepo`), `Name` its short form. `Owners` are the owners of its apps.
    type RepoInfo =
        { Url: string
          Name: string
          Systems: string list
          Owners: string list
          Apps: Index.Entity list
          Types: int
          ByLifecycle: (string * int) list
          ByTier: (string * int) list }

    /// Counting context, built once per call.
    type private Ctx =
        { Index: Index.Index
          Apps: Index.Entity list
          /// Types per (system, app).
          TypeCounts: Map<string * string, int>
          AppByKey: Map<string * string, Index.Entity> }

    let private ctxOf (index: Index.Index) : Ctx =
        let apps = index.Entities |> List.filter (fun e -> e.Kind = Index.App)
        { Index = index
          Apps = apps
          TypeCounts =
            index.Entities
            |> List.filter (fun e -> e.Kind = Index.Type)
            |> List.countBy (fun e -> e.System, e.App)
            |> Map.ofList
          AppByKey = apps |> List.map (fun a -> (a.System, a.Name), a) |> Map.ofList }

    let private typesOf (ctx: Ctx) (a: Index.Entity) = Map.tryFind (a.System, a.Name) ctx.TypeCounts |> Option.defaultValue 0

    let private countValues (values: string list) =
        values |> List.map (fun v -> if v.Trim() = "" then Unspecified else v.Trim()) |> List.countBy id

    let private buildOwners (ctx: Ctx) : OwnerInfo list =
        Resolve.ownerNames ctx.Index
        |> List.map (fun name ->
            let apps = ctx.Apps |> List.filter (fun a -> same a.Owner name)
            let ownSystems =
                ctx.Index.Entities |> List.filter (fun e -> e.Kind = Index.System && same e.Owner name) |> List.map (_.Name)
            { Name = name
              Systems = (apps |> List.map (_.System) |> List.filter (fun s -> s <> "")) @ ownSystems |> List.distinct |> List.sortBy lower
              Apps = apps |> List.sortBy (fun a -> lower a.Name, a.Id)
              Types = apps |> List.sumBy (typesOf ctx)
              ByLifecycle = countValues (apps |> List.map (_.Lifecycle)) |> List.sortBy (fun (v, n) -> -n, lower v)
              ByTier = countValues (apps |> List.map (_.Tier)) |> List.sortBy (fun (v, _) -> lower v) })

    /// The owners of the index, in name order.
    let owners (index: Index.Index) : OwnerInfo list = buildOwners (ctxOf index)

    let private inRepo (url: string) (a: Index.Entity) = same (Resolve.repoOfApp a) url

    let private buildRepos (ctx: Ctx) : RepoInfo list =
        Resolve.repoUrls ctx.Index
        |> List.map (fun url ->
            let apps = ctx.Apps |> List.filter (inRepo url)
            { Url = url
              Name = RepositorySettings.shortName url
              Systems = apps |> List.map (_.System) |> List.filter (fun s -> s <> "") |> List.distinct |> List.sortBy lower
              Owners = apps |> List.map (_.Owner) |> List.filter (fun o -> o.Trim() <> "") |> List.distinctBy lower |> List.sortBy lower
              Apps = apps |> List.sortBy (fun a -> lower a.Name, a.Id)
              Types = apps |> List.sumBy (typesOf ctx)
              ByLifecycle = countValues (apps |> List.map (_.Lifecycle)) |> List.sortBy (fun (v, n) -> -n, lower v)
              ByTier = countValues (apps |> List.map (_.Tier)) |> List.sortBy (fun (v, _) -> lower v) })

    /// The repositories of the index (apps that name none are one `Resolve.UnknownRepo`), in name order.
    let repos (index: Index.Index) : RepoInfo list = buildRepos (ctxOf index)

    /// The counts of an app from the same walk `show`, `uses` and `used-by` make (`Index.neighbours` over `Collaborates`,
    /// class level nodes left out), so each equals the length of what that verb lists.
    let private neighbourEntities (index: Index.Index) (e: Index.Entity) (way: Index.Way) : Index.Entity list =
        match Index.neighbours index e.Id way [ Index.Collaborates ] 1 with
        | Some t -> t.Branches |> List.map (_.Entity) |> List.filter (fun x -> x.Kind <> Index.Type)
        | None -> []

    let private connectionsOf (index: Index.Index) (e: Index.Entity) : Connections =
        let side = neighbourEntities index e
        let isUser (x: Index.Entity) = x.Kind = Index.User
        let outs, ins = side Index.Out, side Index.In
        { Uses = outs |> List.filter (isUser >> not) |> List.length
          UsedBy = ins |> List.filter (isUser >> not) |> List.length
          Users = ins |> List.filter isUser |> List.length }

    let private rowOfEntity (ctx: Ctx) (e: Index.Entity) : Row =
        let r = Resolve.refOfEntity e
        let appsIn = ctx.Apps |> List.filter (fun a -> a.System = e.Name)
        { Kind = r.Kind; Id = e.Id; Name = e.Name; Qualified = r.Qualified; Summary = e.Summary; System = e.System; App = e.App
          Owner = e.Owner; Lifecycle = e.Lifecycle; Tier = e.Tier; AppKind = e.AppKind; Tech = e.Tech; Source = e.Source
          Line = e.Line; Systems = []
          Totals = (match e.Kind with Index.App | Index.System -> e.Totals | _ -> None)
          Metrics = (if e.Kind = Index.Type then e.Metrics else None)
          Connections = (if e.Kind = Index.App then Some (connectionsOf ctx.Index e) else None)
          UsesNames = None
          Apps = (if e.Kind = Index.System then appsIn.Length else 0)
          Types =
              match e.Kind with
              | Index.App -> typesOf ctx e
              | Index.System -> appsIn |> List.sumBy (typesOf ctx)
              | _ -> 0 }

    let private rowOfOwner (o: OwnerInfo) : Row =
        { Kind = "owner"; Id = o.Name; Name = o.Name; Qualified = o.Name; Summary = ""; System = ""; App = ""; Owner = ""
          Lifecycle = ""; Tier = ""; AppKind = ""; Tech = ""; Source = ""; Line = 0; Apps = o.Apps.Length; Types = o.Types
          Connections = None; UsesNames = None; Systems = o.Systems; Totals = None; Metrics = None }

    let private rowOfRepo (r: RepoInfo) : Row =
        { Kind = "repo"; Id = r.Url; Name = r.Name; Qualified = r.Name; Summary = ""; System = ""; App = ""; Owner = ""
          Lifecycle = ""; Tier = ""; AppKind = ""; Tech = ""; Source = ""; Line = 0; Apps = r.Apps.Length; Types = r.Types
          Connections = None; UsesNames = None; Systems = r.Systems; Totals = None; Metrics = None }

    /// The row of a pointer (a type or app row is the entity; an owner or repo is derived).
    let rowOf (index: Index.Index) (r: Resolve.Ref) : Row option =
        let ctx = ctxOf index
        match r.Kind with
        | "owner" -> buildOwners ctx |> List.tryFind (fun o -> same o.Name r.Name) |> Option.map rowOfOwner
        | "repo" -> buildRepos ctx |> List.tryFind (fun x -> same x.Url r.Id) |> Option.map rowOfRepo
        | _ -> Map.tryFind r.Id index.ById |> Option.map (rowOfEntity ctx)

    // ------------------------------------------------------------------------------------------ filters

    /// The filters of `ls` and `find`. Different filters combine with AND, the values of one filter with OR. Names compare
    /// ignoring case. `Apps` takes `App` or `System/App`.
    type Filters =
        { Systems: string list
          Owners: string list
          /// Repositories, as typed (a url, `org/repo` or the repository name), compared with each app's normalised repository.
          Repos: string list
          Lifecycles: string list
          Tiers: string list
          Kinds: string list
          Techs: string list
          Apps: string list
          /// Tags (ADR029), compared ignoring case. A thing matches when it has any of them.
          Tags: string list
          /// Apps nothing depends on: `used-by` is 0 (apps only; users do not count, they are not apps).
          Unused: bool
          /// Apps that depend on nothing: `uses` is 0 (apps only).
          NoUses: bool
          /// Not a filter but an output option that shares the apps-only rule (ADR032): list the names each app uses.
          Edges: bool }

    module Filters =
        let empty : Filters =
            { Systems = []; Owners = []; Repos = []; Lifecycles = []; Tiers = []; Kinds = []; Techs = []; Apps = []; Tags = []
              Unused = false; NoUses = false; Edges = false }

        let isEmpty (f: Filters) = f = empty

        /// The filters that are set, by flag name.
        let set (f: Filters) : string list =
            [ if not f.Systems.IsEmpty then "system"
              if not f.Owners.IsEmpty then "owner"
              if not f.Repos.IsEmpty then "repo"
              if not f.Lifecycles.IsEmpty then "lifecycle"
              if not f.Tiers.IsEmpty then "tier"
              if not f.Kinds.IsEmpty then "kind"
              if not f.Techs.IsEmpty then "tech"
              if not f.Apps.IsEmpty then "app"
              if not f.Tags.IsEmpty then "tag"
              if f.Unused then "unused"
              if f.NoUses then "no-uses"
              if f.Edges then "edges" ]

    /// The filters a noun has (the design's filter table).
    let filtersOf (noun: Resolve.Noun) : string list =
        match noun with
        | Resolve.Noun.System -> [ "owner"; "repo" ]
        | Resolve.Noun.App -> [ "system"; "owner"; "repo"; "lifecycle"; "tier"; "kind"; "tech"; "tag"; "unused"; "no-uses"; "edges" ]
        | Resolve.Noun.Owner -> [ "system"; "repo" ]
        | Resolve.Noun.Repo -> [ "system"; "owner" ]
        | Resolve.Noun.Type -> [ "system"; "owner"; "lifecycle"; "tier"; "app"; "tag" ]

    /// The kind a `find` without terms lists: the first of apps, systems, owners that has every filter set. None when no
    /// filter is set or no one kind has them all.
    let listingNoun (f: Filters) : Resolve.Noun option =
        if (Filters.set f).IsEmpty then None
        else
            [ Resolve.Noun.App; Resolve.Noun.System; Resolve.Noun.Owner; Resolve.Noun.Repo ]
            |> List.tryFind (fun n -> Filters.set f |> List.forall (fun x -> List.contains x (filtersOf n)))

    /// A set filter the noun does not have, as an error naming both: a filter is rejected, never ignored.
    let private rejected (noun: Resolve.Noun) (f: Filters) : string option =
        let has = filtersOf noun
        match Filters.set f |> List.filter (fun x -> not (List.contains x has)) with
        | [] -> None
        | bad :: _ ->
            let flags = has |> List.map (fun x -> "--" + x) |> String.concat ", "
            Some $"{Resolve.Noun.name noun} does not have --{bad}. Its filters: {flags}."

    let private anyOf (wanted: string list) (actual: string) = wanted.IsEmpty || wanted |> List.exists (same actual)

    /// The app entity a type belongs to (its lifecycle, tier and owner are the type's).
    let private appOfType (ctx: Ctx) (e: Index.Entity) = Map.tryFind (e.System, e.App) ctx.AppByKey

    /// The entity has any of the tags (none wanted: every entity does).
    let private hasTag (wanted: string list) (e: Index.Entity) =
        wanted.IsEmpty || wanted |> List.exists (fun w -> e.Tags |> List.exists (same w))

    let private matchesApp (wanted: string list) (e: Index.Entity) =
        wanted.IsEmpty
        || wanted
           |> List.exists (fun w ->
               match w.Split('/') |> Array.map (fun p -> p.Trim()) |> List.ofArray with
               | [ a ] -> same a e.App
               | [ s; a ] -> same s e.System && same a e.App
               | _ -> false)

    /// The app is in one of the wanted repositories: each is a normalised url, `org/repo` or the name at the end of it.
    let private matchesRepo (wanted: string list) (a: Index.Entity) =
        wanted.IsEmpty
        || (let url = Resolve.repoOfApp a
            let short = lower (RepositorySettings.shortName url)
            wanted
            |> List.exists (fun w ->
                let w = lower (RepositorySettings.normalise RepositorySettings.builtIn w)
                w = lower url || w = short || short.EndsWith("/" + w)))

    let private keeps (ctx: Ctx) (noun: Resolve.Noun) (f: Filters) : Row -> bool =
        fun (row: Row) ->
            match noun with
            | Resolve.Noun.System ->
                let ownerOk =
                    f.Owners.IsEmpty
                    || (anyOf f.Owners row.Owner && row.Owner <> "")
                    || ctx.Apps |> List.exists (fun a -> a.System = row.Name && anyOf f.Owners a.Owner && a.Owner <> "")
                ownerOk && (f.Repos.IsEmpty || ctx.Apps |> List.exists (fun a -> a.System = row.Name && matchesRepo f.Repos a))
            | Resolve.Noun.App ->
                anyOf f.Systems row.System && anyOf f.Owners row.Owner && matchesRepo f.Repos (Map.find row.Id ctx.Index.ById)
                && anyOf f.Lifecycles row.Lifecycle && anyOf f.Tiers row.Tier && anyOf f.Kinds row.AppKind && anyOf f.Techs row.Tech
                && hasTag f.Tags (Map.find row.Id ctx.Index.ById)
                && (not f.Unused || (match row.Connections with Some c -> c.UsedBy = 0 | None -> false))
                && (not f.NoUses || (match row.Connections with Some c -> c.Uses = 0 | None -> false))
            | Resolve.Noun.Owner ->
                (f.Systems.IsEmpty || row.Systems |> List.exists (anyOf f.Systems))
                && (f.Repos.IsEmpty || ctx.Apps |> List.exists (fun a -> same a.Owner row.Name && matchesRepo f.Repos a))
            | Resolve.Noun.Repo ->
                (f.Systems.IsEmpty || row.Systems |> List.exists (anyOf f.Systems))
                && (f.Owners.IsEmpty
                    || ctx.Apps |> List.exists (fun a -> inRepo row.Id a && a.Owner.Trim() <> "" && anyOf f.Owners a.Owner))
            | Resolve.Noun.Type ->
                let e = (Map.find row.Id ctx.Index.ById)
                let app = appOfType ctx e
                let from (get: Index.Entity -> string) = app |> Option.map get |> Option.defaultValue ""
                anyOf f.Systems row.System && matchesApp f.Apps e
                && anyOf f.Owners (from (_.Owner)) && anyOf f.Lifecycles (from (_.Lifecycle)) && anyOf f.Tiers (from (_.Tier))
                && hasTag f.Tags e

    /// With `Filters.Edges`, the apps' rows carry the names they use: the entries `app uses` lists at depth 1 (the same
    /// `Index.neighbours` walk as the counts, users and class level nodes left out), distinct, in name order (ADR032).
    let private withEdges (ctx: Ctx) (f: Filters) (rows: Row list) : Row list =
        if not f.Edges then rows
        else
            rows
            |> List.map (fun r ->
                match Map.tryFind r.Id ctx.Index.ById with
                | Some e when e.Kind = Index.App ->
                    let names =
                        neighbourEntities ctx.Index e Index.Out
                        |> List.filter (fun x -> x.Kind <> Index.User)
                        |> List.map (_.Name)
                        |> List.distinct
                        |> List.sortBy (fun n -> lower n, n)
                    { r with UsesNames = Some names }
                | _ -> r)

    let private rowsOf (ctx: Ctx) (noun: Resolve.Noun) : Row list =
        match noun with
        | Resolve.Noun.Owner -> buildOwners ctx |> List.map rowOfOwner
        | Resolve.Noun.Repo -> buildRepos ctx |> List.map rowOfRepo
        | _ ->
            let kind = match noun with Resolve.Noun.System -> Index.System | Resolve.Noun.App -> Index.App | _ -> Index.Type
            ctx.Index.Entities |> List.filter (fun e -> e.Kind = kind) |> List.map (rowOfEntity ctx)

    // ------------------------------------------------------------------------------------------ ranking

    /// A relevance score of a row for the terms (0: not a match): the sum over the terms of the best of an exact name,
    /// a name prefix, a substring of the name, a word of the name starting with it, then the summary, owner and system.
    /// A stand-in for a search engine's ranking; a caller with a better one passes the ranked ids instead.
    let score (terms: string list) (row: Row) : int =
        let name = lower row.Name
        let words = Index.Text.words row.Name
        terms
        |> List.sumBy (fun t ->
            let t = lower t
            if t = "" then 0
            elif name = t then 100
            elif name.StartsWith t then 60
            elif name.Contains t then 40
            elif words |> List.exists (fun w -> w.StartsWith t) then 30
            elif (lower row.Summary).Contains t then 10
            elif (lower row.Owner).Contains t || (lower row.System).Contains t then 5
            else 0)

    let private byName (rows: Row list) = rows |> List.sortBy (fun r -> lower r.Name, r.Qualified, r.Id)

    // ------------------------------------------------------------------------------------------ sorting (ADR038)

    /// What `--sort` orders `ls` and `find` by. The metric keys compare the raw measure: `Density` is cognitive complexity per
    /// 100 lines of code, `DensityCc` cyclomatic per 100, `Worst` the worst single member's cognitive complexity, `Size` the
    /// lines of code, `Types` the number of measured types and `Annotated` the annotated share of the lines of code.
    [<RequireQualifiedAccess>]
    type SortKey =
        | Name
        | Density
        | DensityCc
        | Worst
        | Size
        | Types
        | Annotated

    module SortKey =
        let all = [ SortKey.Name; SortKey.Density; SortKey.DensityCc; SortKey.Worst; SortKey.Size; SortKey.Types; SortKey.Annotated ]

        /// The key as written in `--sort`.
        let name (k: SortKey) =
            match k with
            | SortKey.Name -> "name"
            | SortKey.Density -> "density"
            | SortKey.DensityCc -> "density-cc"
            | SortKey.Worst -> "worst"
            | SortKey.Size -> "size"
            | SortKey.Types -> "types"
            | SortKey.Annotated -> "annotated"

        let names : string list = all |> List.map name

        /// The key for `--sort` text (case does not matter), or the error naming the keys there are.
        let parse (text: string) : Result<SortKey, string> =
            match all |> List.tryFind (fun k -> name k = lower text) with
            | Some k -> Ok k
            | None ->
                let keys = String.concat ", " names
                Error $"Unknown sort key '{text}'. Keys: {keys}."

        /// Whether `--sort` ascends by default: only by name. The metric keys put the highest first.
        let ascendsByDefault (k: SortKey) = (k = SortKey.Name)

    /// The sort keys a noun has: apps and systems have all, types their own size and worst member, owners only the name.
    let sortKeysOf (noun: Resolve.Noun) : SortKey list =
        match noun with
        | Resolve.Noun.System | Resolve.Noun.App -> SortKey.all
        | Resolve.Noun.Type -> [ SortKey.Name; SortKey.Worst; SortKey.Size ]
        | _ -> [ SortKey.Name ]

    /// A sort key the noun does not have, as an error naming both (as `rejected` does for a filter).
    let private rejectedSort (noun: Resolve.Noun) (sort: SortKey option) : string option =
        match sort with
        | Some k when not (List.contains k (sortKeysOf noun)) ->
            let has = sortKeysOf noun |> List.map SortKey.name |> String.concat ", "
            Some $"{Resolve.Noun.name noun} does not have --sort {SortKey.name k}. Its sort keys: {has}."
        | _ -> None

    /// The value a row is sorted on; None when it has none (not measured, or nothing to divide by).
    let private sortValue (key: SortKey) (r: Row) : float option =
        let ofTotals (f: Analysis.CodeTotals -> float option) = r.Totals |> Option.bind f
        match key with
        | SortKey.Name -> None
        | SortKey.Density -> ofTotals Analysis.Totals.densityCogC
        | SortKey.DensityCc -> ofTotals Analysis.Totals.densityCc
        | SortKey.Annotated -> ofTotals Analysis.Totals.annotatedShareOfLloc
        | SortKey.Types -> ofTotals (fun t -> Some (float t.Types))
        | SortKey.Worst ->
            match r.Totals, r.Metrics with
            | Some t, _ -> Some (float t.Total.MaxCogC)
            | None, Some m -> Some (float m.MaxCogC)
            | None, None -> None
        | SortKey.Size ->
            match r.Totals, r.Metrics with
            | Some t, _ -> Some (float t.Total.Lloc)
            | None, Some m -> Some (float m.Lloc)
            | None, None -> None

    /// `rows` in the order of `key`. Highest first for a metric and A to Z for the name unless `descending` says otherwise. A row
    /// with no value always comes last, in name order, whatever the direction. Ties are in name order (lower-cased name, then
    /// qualified name, then id), compared ordinally so both CLIs agree.
    let private sortBy (key: SortKey) (descending: bool option) (rows: Row list) : Row list =
        let desc = defaultArg descending (not (SortKey.ascendsByDefault key))
        let tie (r: Row) = lower r.Name, r.Qualified, r.Id
        match key with
        | SortKey.Name ->
            if desc then rows |> List.sortWith (fun a b -> compare (tie b) (tie a)) else byName rows
        | _ ->
            let valued = rows |> List.choose (fun r -> sortValue key r |> Option.map (fun v -> v, r))
            let missing = rows |> List.filter (fun r -> (sortValue key r).IsNone)
            let ordered =
                valued
                |> List.sortWith (fun (va, a) (vb, b) ->
                    let c = compare va vb
                    let c = if desc then -c else c
                    if c <> 0 then c else compare (tie a) (tie b))
                |> List.map snd
            ordered @ byName missing

    let private exactName (terms: string list) (row: Row) = lower row.Name = lower (String.concat " " terms)

    /// `rows` ordered by relevance to the terms and cut to the matches. `ranking` is a pre-ranked list of ids (best
    /// first; ids it does not list are not matches); with none, `score` ranks. Rows named exactly by the terms come first.
    let private rank (terms: string list) (ranking: string list option) (rows: Row list) : Row list =
        let ordered =
            match ranking with
            | Some ids ->
                let position = ids |> List.mapi (fun i id -> id, i) |> List.rev |> Map.ofList
                rows
                |> List.choose (fun r -> Map.tryFind r.Id position |> Option.map (fun p -> p, r))
                |> List.sortBy (fun (p, r) -> p, lower r.Name, r.Id)
                |> List.map snd
            | None ->
                rows
                |> List.map (fun r -> score terms r, r)
                |> List.filter (fun (s, _) -> s > 0)
                |> List.sortBy (fun (s, r) -> -s, lower r.Name, r.Qualified, r.Id)
                |> List.map snd
        let exact, rest = ordered |> List.partition (exactName terms)
        exact @ rest

    // ------------------------------------------------------------------------------------------ ls

    type ListOptions =
        { Filters: Filters
          /// The search terms; none lists by name.
          Terms: string list
          /// Ids pre-ranked by a search engine, best first. Used when there are terms (owners have no ids there and are
          /// always ranked by `score`).
          Ranking: string list option
          Limit: int option
          Offset: int
          /// Order by this instead of the name (or, with terms, instead of the relevance), before `Offset` and `Limit` cut.
          Sort: SortKey option
          /// With `Sort`: the direction. None is the key's default (highest first for a metric, A to Z for the name).
          Descending: bool option }

    module ListOptions =
        let empty : ListOptions =
            { Filters = Filters.empty; Terms = []; Ranking = None; Limit = None; Offset = 0; Sort = None; Descending = None }

    /// A page of `ls`: `Total` is the number of matches before `Offset` and `Limit`.
    type Page =
        { Noun: Resolve.Noun
          Total: int
          Offset: int
          Rows: Row list
          /// `system ls` only: the code of shared projects that no app reaches (ADR038), when any was measured.
          Unplaced: Analysis.CodeTotals option }

    /// `ls` of a noun. An error (the text to print) for a filter the noun does not have, and for `type ls` with neither
    /// `--app` nor `--system`.
    let ls (index: Index.Index) (noun: Resolve.Noun) (options: ListOptions) : Result<Page, string> =
        match rejected noun options.Filters |> Option.orElse (rejectedSort noun options.Sort) with
        | Some e -> Error e
        | None ->
            if noun = Resolve.Noun.Type && options.Filters.Apps.IsEmpty && options.Filters.Systems.IsEmpty then
                let n = index.Entities |> List.filter (fun e -> e.Kind = Index.Type) |> List.length
                Error $"type ls needs --app or --system: the index holds {n} types, so list one app or system at a time."
            else
                let ctx = ctxOf index
                let derived = noun = Resolve.Noun.Owner || noun = Resolve.Noun.Repo
                let matching = rowsOf ctx noun |> List.filter (keeps ctx noun options.Filters)
                let terms = options.Terms |> List.filter (fun t -> t.Trim() <> "")
                let ordered =
                    if terms.IsEmpty then byName matching
                    else rank terms (if derived then None else options.Ranking) matching
                let ordered =
                    match options.Sort with
                    | Some key -> sortBy key options.Descending ordered
                    | None -> ordered
                let skipped = ordered |> List.skip (min (max 0 options.Offset) ordered.Length)
                let rows = match options.Limit with Some n -> skipped |> List.truncate (max 0 n) | None -> skipped
                let rows = withEdges ctx options.Filters rows
                let unplaced =
                    if noun = Resolve.Noun.System then index.Unplaced |> Option.filter (fun t -> t.Types > 0) else None
                Ok { Noun = noun; Total = ordered.Length; Offset = max 0 options.Offset; Rows = rows; Unplaced = unplaced }

    // ------------------------------------------------------------------------------------------ roll-ups

    /// One app level collaboration behind a roll-up.
    type RollupEdge = { From: Resolve.Ref; To: Resolve.Ref; Link: Index.Link }

    /// What a system, owner or repo uses (or is used by): the thing at the other end, the number of app edges, and with
    /// `expand` those edges.
    type Rollup =
        { Other: Resolve.Ref
          Count: int
          Edges: RollupEdge list }

    let private isNodeId (id: string) = id.StartsWith "app:" || id.StartsWith "sys:" || id.StartsWith "user:"

    let private systemRef (ctx: Ctx) (name: string) : Resolve.Ref option =
        ctx.Index.Entities
        |> List.tryFind (fun e -> e.Kind = Index.System && e.Name = name)
        |> Option.map Resolve.refOfEntity

    /// Edges between the ids in `mine` and everything else, grouped by `groupOf` the entity at the other end. An edge
    /// whose far end is in `mine` or groups to `self` is inside and is left out. `uses`: the links leaving `mine`.
    let private rollup (ctx: Ctx) (uses: bool) (expand: bool) (mine: Set<string>) (self: Resolve.Ref -> bool) (groupOf: Index.Entity -> Resolve.Ref) : Rollup list =
        ctx.Index.Links
        |> List.filter (fun l -> l.Kind = Index.Collaborates && isNodeId l.From && isNodeId l.To)
        |> List.choose (fun l ->
            let mineEnd, otherEnd = if uses then l.From, l.To else l.To, l.From
            if not (mine.Contains mineEnd) || mine.Contains otherEnd then None
            else
                match Map.tryFind otherEnd ctx.Index.ById, Map.tryFind mineEnd ctx.Index.ById with
                | Some other, Some me ->
                    let group = groupOf other
                    if self group then None
                    else
                        let a, b = if uses then me, other else other, me
                        Some (group, { From = Resolve.refOfEntity a; To = Resolve.refOfEntity b; Link = l })
                | _ -> None)
        |> List.groupBy (fun (g, _) -> g.Id)
        |> List.map (fun (_, xs) ->
            { Other = fst xs.Head
              Count = xs.Length
              Edges = if expand then xs |> List.map snd else [] })
        |> List.sortBy (fun r -> lower r.Other.Name, r.Other.Id)

    let private systemRollup (ctx: Ctx) (uses: bool) (expand: bool) (system: Index.Entity) : Rollup list =
        let mine =
            system.Id :: (ctx.Apps |> List.filter (fun a -> a.System = system.Name) |> List.map (_.Id)) |> Set.ofList
        let groupOf (other: Index.Entity) =
            match other.Kind with
            | Index.System -> Resolve.refOfEntity other
            | Index.App when other.System <> "" -> systemRef ctx other.System |> Option.defaultValue (Resolve.refOfEntity other)
            | _ -> Resolve.refOfEntity other
        rollup ctx uses expand mine (fun g -> g.Id = system.Id) groupOf

    let private ownerRollup (ctx: Ctx) (uses: bool) (expand: bool) (owner: OwnerInfo) : Rollup list =
        let mine = owner.Apps |> List.map (_.Id) |> Set.ofList
        let groupOf (other: Index.Entity) =
            match other.Kind with
            | Index.App -> Resolve.ownerRef (if other.Owner.Trim() = "" then "(unknown)" else other.Owner.Trim())
            | _ -> Resolve.refOfEntity other
        rollup ctx uses expand mine (fun g -> g.Kind = "owner" && same g.Name owner.Name) groupOf

    let private repoRollup (ctx: Ctx) (uses: bool) (expand: bool) (repo: RepoInfo) : Rollup list =
        let mine = repo.Apps |> List.map (_.Id) |> Set.ofList
        let groupOf (other: Index.Entity) =
            match other.Kind with
            | Index.App -> Resolve.repoRef (Resolve.repoOfApp other)
            | _ -> Resolve.refOfEntity other
        rollup ctx uses expand mine (fun g -> g.Kind = "repo" && same g.Id repo.Url) groupOf

    // ------------------------------------------------------------------------------------------ show

    /// `show` of one thing. `Entity` is None for an owner or repo (see `Owner` and `Repo`). The link lists are `(link, entity at the other
    /// end)`: for an app, `Uses` and `UsedBy` are its collaborations with other apps, systems and people; for a type,
    /// its component dependencies, with `Collaborators` its collaborations and `Structure` its references and
    /// inheritance (both ways). A system, owner or repo has the roll-ups instead.
    type Show =
        { Ref: Resolve.Ref
          Entity: Index.Entity option
          Owner: OwnerInfo option
          Repo: RepoInfo option
          /// An app or type: the system it is in (when the index has it).
          SystemRef: Resolve.Ref option
          /// A type: the app it is in (when the index has it).
          AppRef: Resolve.Ref option
          /// A system, owner or repo: its apps.
          Apps: Row list
          /// A system or repo: the owners of its apps.
          Owners: string list
          /// An app, system, owner or repo: the number of types it holds.
          TypeCount: int
          Uses: (Index.Link * Index.Entity) list
          UsedBy: (Index.Link * Index.Entity) list
          Collaborators: (Index.Link * Index.Entity) list
          Structure: (Index.Link * Index.Entity) list
          /// All links of the entity at depth 1 (the compact format counts and lists them).
          Links: Index.LinkSummary
          UsesRollup: Rollup list
          UsedByRollup: Rollup list }

    let private notType (_: Index.Link, e: Index.Entity) = e.Kind <> Index.Type

    /// Everything `show` prints about `r`; None when it is not in the index.
    let show (index: Index.Index) (r: Resolve.Ref) : Show option =
        let ctx = ctxOf index
        let empty : Show =
            { Ref = r; Entity = None; Owner = None; Repo = None; SystemRef = None; AppRef = None; Apps = []; Owners = []; TypeCount = 0; Uses = []; UsedBy = []
              Collaborators = []; Structure = []; Links = { Out = []; In = [] }; UsesRollup = []; UsedByRollup = [] }
        match r.Kind with
        | "owner" ->
            buildOwners ctx
            |> List.tryFind (fun o -> same o.Name r.Name)
            |> Option.map (fun o ->
                { empty with
                    Ref = Resolve.ownerRef o.Name
                    Owner = Some o
                    Apps = o.Apps |> List.map (rowOfEntity ctx)
                    TypeCount = o.Types
                    UsesRollup = ownerRollup ctx true false o
                    UsedByRollup = ownerRollup ctx false false o })
        | "repo" ->
            buildRepos ctx
            |> List.tryFind (fun x -> same x.Url r.Id)
            |> Option.map (fun x ->
                { empty with
                    Ref = Resolve.repoRef x.Url
                    Repo = Some x
                    Apps = x.Apps |> List.map (rowOfEntity ctx)
                    Owners = x.Owners
                    TypeCount = x.Types
                    UsesRollup = repoRollup ctx true false x
                    UsedByRollup = repoRollup ctx false false x })
        | _ ->
            Map.tryFind r.Id index.ById
            |> Option.map (fun e ->
                let links = Index.links index e.Id
                let ofKind (kinds: Index.LinkKind list) (xs: (Index.Link * Index.Entity) list) =
                    xs |> List.filter (fun (l, _) -> List.contains l.Kind kinds)
                let basis =
                    { empty with
                        Ref = Resolve.refOfEntity e
                        Entity = Some e
                        Links = links
                        SystemRef = (if e.Kind = Index.System then None else systemRef ctx e.System)
                        AppRef = (if e.Kind = Index.Type then appOfType ctx e |> Option.map Resolve.refOfEntity else None) }
                match e.Kind with
                | Index.App ->
                    { basis with
                        TypeCount = typesOf ctx e
                        Uses = links.Out |> ofKind [ Index.Collaborates ] |> List.filter notType
                        UsedBy = links.In |> ofKind [ Index.Collaborates ] |> List.filter notType }
                | Index.System ->
                    let apps = ctx.Apps |> List.filter (fun a -> a.System = e.Name)
                    { basis with
                        Apps = apps |> List.sortBy (fun a -> lower a.Name, a.Id) |> List.map (rowOfEntity ctx)
                        Owners = apps |> List.map (_.Owner) |> List.filter (fun o -> o.Trim() <> "") |> List.distinctBy lower |> List.sortBy lower
                        TypeCount = apps |> List.sumBy (typesOf ctx)
                        UsesRollup = systemRollup ctx true false e
                        UsedByRollup = systemRollup ctx false false e }
                | Index.Type ->
                    { basis with
                        Uses = links.Out |> ofKind [ Index.Uses ]
                        UsedBy = links.In |> ofKind [ Index.Uses ]
                        Collaborators = (links.Out @ links.In) |> ofKind [ Index.Collaborates ]
                        Structure = (links.Out @ links.In) |> ofKind [ Index.References; Index.Inherits ] }
                | Index.User ->
                    { basis with
                        Uses = links.Out |> ofKind [ Index.Collaborates ] |> List.filter notType
                        UsedBy = links.In |> ofKind [ Index.Collaborates ] |> List.filter notType })

    // ------------------------------------------------------------------------------------------ uses / used-by

    /// `Index.Out`: what it uses; `Index.In`: what uses it.
    type Relation =
        { Root: Resolve.Ref
          RootEntity: Index.Entity option
          Way: Index.Way
          Depth: int
          /// An app or type: the tree (an app's collaborations, a type's component dependencies).
          Branches: Index.Branch list
          /// A system, owner or repo: the app edges rolled up, with the edges themselves under `expand`.
          Rollups: Rollup list
          Expanded: bool }

    type RelationOptions =
        { /// 1 or 2 (clamped). Roll-ups are always 1.
          Depth: int
          /// The link kinds followed; none: an app's collaborations, a type's component dependencies.
          Edges: Index.LinkKind list
          /// A system, owner or repo: list the underlying app edges.
          Expand: bool }

    module RelationOptions =
        let defaults : RelationOptions = { Depth = 1; Edges = []; Expand = false }

    /// What `--depth` takes, for the error and the help.
    let depthAdvice =
        "uses and used-by follow 1 or 2 steps, or all for the whole chain. For the apps and teams a failure reaches, use impact."

    /// The error for a depth that is not 1, 2 or all. `shown` is the value as typed.
    let depthError (shown: string) = $"Invalid depth {shown}. Valid: 1, 2, all. {depthAdvice}"

    /// `--depth` as typed: a whole number of 1 or more, or `all` (`Index.AllDepth`), or the error of `depthError`.
    let parseDepth (s: string) : Result<int, string> =
        let t = s.Trim()
        if t.ToLowerInvariant() = "all" then Ok Index.AllDepth
        else
            match System.Int32.TryParse t with
            | true, d when d >= 1 -> Ok d
            | _ -> Error (depthError $"'{t}'")

    let rec private prune (keep: Index.Entity -> bool) (bs: Index.Branch list) : Index.Branch list =
        bs |> List.filter (fun b -> keep b.Entity) |> List.map (fun b -> { b with Children = prune keep b.Children })

    /// What `r` uses (`Index.Out`) or is used by (`Index.In`). None when `r` is not in the index. `Index.Both` is read
    /// as `Index.Out`.
    let relation (index: Index.Index) (way: Index.Way) (r: Resolve.Ref) (options: RelationOptions) : Relation option =
        let way = if way = Index.In then Index.In else Index.Out
        let ctx = ctxOf index
        let depth = max 1 options.Depth
        let basis =
            { Root = r; RootEntity = None; Way = way; Depth = depth; Branches = []; Rollups = []; Expanded = options.Expand }
        match r.Kind with
        | "owner" ->
            buildOwners ctx
            |> List.tryFind (fun o -> same o.Name r.Name)
            |> Option.map (fun o -> { basis with Root = Resolve.ownerRef o.Name; Depth = 1; Rollups = ownerRollup ctx (way = Index.Out) options.Expand o })
        | "repo" ->
            buildRepos ctx
            |> List.tryFind (fun x -> same x.Url r.Id)
            |> Option.map (fun x -> { basis with Root = Resolve.repoRef x.Url; Depth = 1; Rollups = repoRollup ctx (way = Index.Out) options.Expand x })
        | _ ->
            match Map.tryFind r.Id index.ById with
            | None -> None
            | Some e ->
                match e.Kind with
                | Index.System ->
                    Some { basis with RootEntity = Some e; Depth = 1; Rollups = systemRollup ctx (way = Index.Out) options.Expand e }
                | _ ->
                    let isType = e.Kind = Index.Type
                    let kinds = if options.Edges.IsEmpty then (if isType then [ Index.Uses ] else [ Index.Collaborates ]) else options.Edges
                    let tree = Index.neighbours index e.Id way kinds depth
                    let branches = tree |> Option.map (_.Branches) |> Option.defaultValue []
                    // class level collaborations hang off apps' far ends too: keep an app's tree to nodes
                    let branches = if isType || not (List.contains Index.Collaborates kinds) then branches else prune (fun x -> x.Kind <> Index.Type) branches
                    Some { basis with RootEntity = Some e; Branches = branches }

    // ------------------------------------------------------------------------------------------ impact

    /// What is affected when an app or system goes down (`Index.impactWith`; a system is its apps taken together, so the
    /// apps inside it are not listed). None for an owner or a type, or an unknown ref.
    let impact (index: Index.Index) (throughEvents: bool) (r: Resolve.Ref) : Index.Impact option =
        match r.Kind with
        | "app" | "system" -> Index.impactWith { ThroughEvents = throughEvents } index r.Id
        | _ -> None

    // ------------------------------------------------------------------------------------------ find

    type Group = { Total: int; Rows: Row list }

    /// `find` results by kind: systems, apps, owners and repos, then the top types.
    type FindResult =
        { Terms: string list
          Systems: Group
          Apps: Group
          Owners: Group
          Repos: Group
          Types: Group
          /// Types not shown.
          TypesMore: int
          /// The `ls` flag that lists all the types of the top type's app: `--app System/App`; "" without types.
          TypesScope: string }

    type FindOptions =
        { /// Nouns to search; none searches all.
          Nouns: Resolve.Noun list
          /// A noun without a set filter cannot match it and is left out.
          Filters: Filters
          /// Ids pre-ranked by a search engine, best first (see `ListOptions.Ranking`).
          Ranking: string list option
          /// Most systems, apps and owners shown.
          Limit: int
          /// Most types shown.
          TypeCap: int
          /// Order each group by this instead of by relevance, before the cap. A group whose noun lacks the key is in name order
          /// when several nouns are searched; a single noun without the key is an error.
          Sort: SortKey option
          Descending: bool option }

    module FindOptions =
        let defaults : FindOptions =
            { Nouns = []; Filters = Filters.empty; Ranking = None; Limit = 20; TypeCap = 5; Sort = None; Descending = None }

    /// Ranked search across systems, apps, owners and types, grouped by kind. An error without terms.
    let find (index: Index.Index) (terms: string list) (options: FindOptions) : Result<FindResult, string> =
        let terms = terms |> List.filter (fun t -> t.Trim() <> "")
        let single = match options.Nouns with [ n ] -> rejectedSort n options.Sort | _ -> None
        if terms.IsEmpty then Error "find needs something to search for."
        elif single.IsSome then Error single.Value
        else
            let ctx = ctxOf index
            let nouns = if options.Nouns.IsEmpty then Resolve.Noun.all else options.Nouns
            let group (noun: Resolve.Noun) (cap: int) : Group =
                let has = filtersOf noun
                let applies = Filters.set options.Filters |> List.forall (fun f -> List.contains f has)
                if not (List.contains noun nouns) || not applies then { Total = 0; Rows = [] }
                else
                    let matching = rowsOf ctx noun |> List.filter (keeps ctx noun options.Filters)
                    let derived = noun = Resolve.Noun.Owner || noun = Resolve.Noun.Repo
                    let ranked = rank terms (if derived then None else options.Ranking) matching
                    let ranked =
                        match options.Sort with
                        | Some key when List.contains key (sortKeysOf noun) -> sortBy key options.Descending ranked
                        | Some _ -> byName ranked
                        | None -> ranked
                    { Total = ranked.Length; Rows = List.truncate cap ranked |> withEdges ctx options.Filters }
            let types = group Resolve.Noun.Type options.TypeCap
            { Terms = terms
              Systems = group Resolve.Noun.System options.Limit
              Apps = group Resolve.Noun.App options.Limit
              Owners = group Resolve.Noun.Owner options.Limit
              Repos = group Resolve.Noun.Repo options.Limit
              Types = types
              TypesMore = types.Total - types.Rows.Length
              TypesScope =
                match types.Rows with
                | [] -> ""
                | top :: _ ->
                    let qualified = [ top.System; top.App ] |> List.filter (fun s -> s <> "") |> String.concat "/"
                    "--app " + (if qualified = "" then top.App else qualified) }
            |> Ok

    // ------------------------------------------------------------------------------------------ names

    /// What shell completion needs: names, no ids.
    type Names =
        { Systems: string list
          Apps: string list
          /// `System/App` of every app.
          QualifiedApps: string list
          Owners: string list
          /// The short names (`org/repo`) of the repositories.
          Repos: string list }

    let names (index: Index.Index) : Names =
        let apps = index.Entities |> List.filter (fun e -> e.Kind = Index.App)
        let sorted (xs: string list) = xs |> List.filter (fun x -> x <> "") |> List.distinct |> List.sortBy (fun x -> lower x, x)
        { Systems = index.Entities |> List.filter (fun e -> e.Kind = Index.System) |> List.map (_.Name) |> sorted
          Apps = apps |> List.map (_.Name) |> sorted
          QualifiedApps = apps |> List.map (fun a -> (Resolve.refOfEntity a).Qualified) |> sorted
          Owners = Resolve.ownerNames index
          Repos = Resolve.repoUrls index |> List.filter (fun u -> u <> Resolve.UnknownRepo) |> List.map RepositorySettings.shortName |> sorted }

    /// The nouns whose names are completed, as written in `names.txt`. Types are not: there are too many.
    let completableNouns = [ "app"; "system"; "owner"; "repo" ]

    /// `names.txt`: one `<noun><TAB><name>` per line. An app is listed by name and as `System/App`.
    let namesText (n: Names) : string =
        let lines (noun: string) (xs: string list) = xs |> List.distinct |> List.map (fun x -> noun + "\t" + x)
        lines "owner" n.Owners @ lines "repo" n.Repos @ lines "system" n.Systems @ lines "app" (n.Apps @ n.QualifiedApps)
        |> String.concat "\n"

    /// The names of `noun` in a `names.txt` text.
    let namesOf (noun: string) (text: string) : string list =
        text.Split('\n')
        |> Array.choose (fun line ->
            let line = line.Trim()
            let t = line.IndexOf '\t'
            if t > 0 && t + 1 < line.Length && line.Substring(0, t) = noun then Some (line.Substring(t + 1)) else None)
        |> List.ofArray

    /// What shell completion offers for `typed`: the names of `noun` that start with it, ignoring case (a leading quote is
    /// not part of the name), unless more than `cap` match (`cap` 0 is no cap), which is nothing.
    let complete (noun: string) (cap: int) (typed: string) (text: string) : string list =
        let prefix = (typed.TrimStart('"', '\'')).ToLowerInvariant()
        let matches = namesOf noun text |> List.filter (fun n -> n.ToLowerInvariant().StartsWith(prefix, System.StringComparison.Ordinal))
        if cap > 0 && matches.Length > cap then [] else matches
