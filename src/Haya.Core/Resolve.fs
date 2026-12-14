namespace Haya.Core

/// Name resolution for the query verbs: turns what a person typed (`PaymentsApi`, `Billing/PaymentsApi`, an id) into
/// one entity of the kind the noun fixes, or says why it cannot. Pure and free of reflection, so it compiles under Fable.
/// Strict on purpose (an exact name, a suffix of a type's full name, a prefix; never a guess): a miss only carries
/// fuzzy-ranked suggestions, it never resolves to one.
module Resolve =

    /// What the person asked about. `Owner` is derived from the apps (there is no owner entity in the index).
    [<RequireQualifiedAccess>]
    type Noun =
        | System
        | App
        | Owner
        | Repo
        | Type

    module Noun =
        let name (n: Noun) =
            match n with
            | Noun.System -> "system"
            | Noun.App -> "app"
            | Noun.Owner -> "owner"
            | Noun.Repo -> "repo"
            | Noun.Type -> "type"

        let tryParse (s: string) =
            match s.Trim().ToLowerInvariant() with
            | "system" -> Some Noun.System
            | "app" -> Some Noun.App
            | "owner" -> Some Noun.Owner
            | "repo" -> Some Noun.Repo
            | "type" -> Some Noun.Type
            | _ -> None

        let all = [ Noun.System; Noun.App; Noun.Owner; Noun.Repo; Noun.Type ]

    /// A pointer to something a verb can be about. `Kind` is the entity kind (`system`, `app`, `type`, `user`) or
    /// `owner` or `repo`. `Qualified` is the form to type to pick exactly this one: `Name` for a system, owner or repo,
    /// `System/App` for an app, `System/App/FullName` for a type. For an owner `Id` is the name; for a repo it is the
    /// normalised url and `Name` its short form (`org/repo`).
    type Ref =
        { Kind: string
          Id: string
          Name: string
          Qualified: string
          System: string
          App: string }

    /// Nothing matched: the closest names of the same kind, and exact name matches of other kinds.
    type Missing =
        { Input: string
          Noun: Noun
          Suggestions: Ref list
          Elsewhere: Ref list }

    type Resolution =
        | Found of Ref
        /// Several matches at the same tier; each `Qualified` is distinct (an id when nothing else is).
        | Ambiguous of Ref list
        | NotFound of Missing

    let private lower (s: string) = s.Trim().ToLowerInvariant()

    let private same (a: string) (b: string) = lower a = lower b

    let private joinNonEmpty (xs: string list) = xs |> List.filter (fun x -> x <> "") |> String.concat "/"

    let private ownerKind = "owner"

    let ownerRef (name: string) : Ref =
        { Kind = ownerKind; Id = name; Name = name; Qualified = name; System = ""; App = "" }

    let private repoKind = "repo"

    /// What a repository with no apps naming one is called, as for owners.
    [<Literal>]
    let UnknownRepo = "(unknown)"

    /// The pointer for a repository given its normalised url (see `RepositorySettings.normalise`).
    let repoRef (url: string) : Ref =
        let name = RepositorySettings.shortName url
        { Kind = repoKind; Id = url; Name = name; Qualified = name; System = ""; App = "" }

    /// The normalised repository of an app: a slug is expanded with the built-in settings (apps analysed with configured
    /// settings already carry a url), and an app that names none is `UnknownRepo`.
    let repoOfApp (e: Index.Entity) : string =
        match RepositorySettings.normalise RepositorySettings.builtIn e.Repository with
        | "" -> UnknownRepo
        | url -> url

    /// The pointer for an entity.
    let refOfEntity (e: Index.Entity) : Ref =
        let qualified =
            match e.Kind with
            | Index.App -> joinNonEmpty [ e.System; e.Name ]
            | Index.Type -> joinNonEmpty [ e.System; e.App; e.FullName ]
            | _ -> e.Name
        { Kind = Index.EntityKind.name e.Kind; Id = e.Id; Name = e.Name; Qualified = qualified; System = e.System; App = e.App }

    /// The distinct owner names of the apps and systems (compared ignoring case; the first spelling in name order wins),
    /// in name order.
    let ownerNames (index: Index.Index) : string list =
        index.Entities
        |> List.filter (fun e -> (e.Kind = Index.App || e.Kind = Index.System) && e.Owner.Trim() <> "")
        |> List.map (fun e -> e.Owner.Trim())
        |> List.sort
        |> List.distinctBy lower
        |> List.sortBy lower

    /// The distinct repositories of the apps (compared ignoring case; the first spelling in order wins), in name order.
    /// Apps that name none are one `UnknownRepo` entry.
    let repoUrls (index: Index.Index) : string list =
        index.Entities
        |> List.filter (fun e -> e.Kind = Index.App)
        |> List.map repoOfApp
        |> List.sort
        |> List.distinctBy lower
        |> List.sortBy (fun u -> lower (RepositorySettings.shortName u), lower u)

    let private entityKindOf (noun: Noun) =
        match noun with
        | Noun.System -> Some Index.System
        | Noun.App -> Some Index.App
        | Noun.Type -> Some Index.Type
        | Noun.Owner | Noun.Repo -> None

    /// Everything the noun can name.
    let candidates (index: Index.Index) (noun: Noun) : Ref list =
        match noun with
        | Noun.Owner -> ownerNames index |> List.map ownerRef
        | Noun.Repo -> repoUrls index |> List.map repoRef
        | _ ->
            let kind = (entityKindOf noun).Value
            index.Entities |> List.filter (fun e -> e.Kind = kind) |> List.map refOfEntity

    // ------------------------------------------------------------------------------------------ similarity

    let private normalise (s: string) =
        s.ToLowerInvariant() |> String.filter System.Char.IsLetterOrDigit

    let private distance (a: string) (b: string) : int =
        let mutable prev = Array.init (b.Length + 1) id
        for i in 1 .. a.Length do
            let cur = Array.zeroCreate (b.Length + 1)
            cur[0] <- i
            for j in 1 .. b.Length do
                let cost = if a[i - 1] = b[j - 1] then 0 else 1
                cur[j] <- min (min (prev[j] + 1) (cur[j - 1] + 1)) (prev[j - 1] + cost)
            prev <- cur
        prev[b.Length]

    let private isSubsequence (q: string) (n: string) =
        let mutable qi = 0
        for c in n do
            if qi < q.Length && q[qi] = c then qi <- qi + 1
        qi = q.Length

    /// How alike a typed name and a real name are, 0.0 to 1.0: the best of the edit distance over the whole name, over
    /// the words of the name (so `paymnts` is close to `PaymentsApi`), a prefix and a subsequence.
    let similarity (query: string) (name: string) : float =
        let q = normalise query
        let n = normalise name
        if q = "" || n = "" then 0.0
        elif q = n then 1.0
        else
            let sim (a: string) (b: string) = 1.0 - float (distance a b) / float (max a.Length b.Length)
            let whole = sim q n
            let words = Index.Text.words name
            let queryWords = Index.Text.words query
            let overlap =
                if words.IsEmpty || queryWords.IsEmpty then 0.0
                else
                    queryWords
                    |> List.map (fun t -> words |> List.map (sim t) |> List.max)
                    |> List.average
                    |> fun s -> s * 0.95
            let prefix = if n.StartsWith q then 0.7 + 0.3 * float q.Length / float n.Length else 0.0
            let subsequence =
                if q.Length >= 3 && isSubsequence q n then 0.4 + 0.4 * float q.Length / float n.Length else 0.0
            max whole (max overlap (max prefix subsequence))

    /// The score a suggestion needs.
    [<Literal>]
    let SuggestionThreshold = 0.55

    /// At most this many suggestions.
    [<Literal>]
    let MaxSuggestions = 5

    // ------------------------------------------------------------------------------------------ resolution

    /// A candidate with what the tiers compare against.
    type private Cand = { Ref: Ref; Full: string }

    let private cands (index: Index.Index) (noun: Noun) : Cand list =
        match noun with
        | Noun.Owner -> candidates index noun |> List.map (fun r -> { Ref = r; Full = r.Name })
        | Noun.Repo -> candidates index noun |> List.map (fun r -> { Ref = r; Full = r.Id })
        | _ ->
            let kind = (entityKindOf noun).Value
            index.Entities
            |> List.filter (fun e -> e.Kind = kind)
            |> List.map (fun e -> { Ref = refOfEntity e; Full = e.FullName })

    /// Qualified refs for an ambiguous set: where two share a qualified form, the id is used instead.
    let private disambiguate (refs: Ref list) : Ref list =
        let counts = refs |> List.countBy (fun r -> lower r.Qualified) |> Map.ofList
        refs
        |> List.map (fun r -> if counts[lower r.Qualified] > 1 then { r with Qualified = r.Id } else r)
        |> List.sortBy (fun r -> lower r.Qualified, r.Id)

    /// `System/App` in front of an app's name, `System/App/` or `App/` (or `System/`) in front of a type's.
    let private scope (noun: Noun) (input: string) (cs: Cand list) : string * Cand list =
        let parts = input.Split('/') |> Array.map (fun p -> p.Trim()) |> List.ofArray
        match noun, parts with
        | Noun.App, [ sys; name ] -> name, cs |> List.filter (fun c -> same c.Ref.System sys)
        | Noun.Type, [ scopePart; name ] ->
            name, cs |> List.filter (fun c -> same c.Ref.App scopePart || same c.Ref.System scopePart)
        | Noun.Type, [ sys; app; name ] ->
            name, cs |> List.filter (fun c -> same c.Ref.System sys && same c.Ref.App app)
        | _ -> input, cs

    /// The first tier at which `c` matches `q`: 0 exact name, 1 (types) a suffix of the full name, 2 a prefix.
    let private tierOf (noun: Noun) (q: string) (c: Cand) : int option =
        let name = lower c.Ref.Name
        let full = lower c.Full
        if name = q then Some 0
        elif noun = Noun.Type && (full = q || full.EndsWith("." + q)) then Some 1
        // a repository: its url, or just the repository name at the end of `org/repo`
        elif noun = Noun.Repo && (full = q || name.EndsWith("/" + q)) then Some (if full = q then 0 else 1)
        elif name.StartsWith q then Some 2
        else None

    let private suggest (index: Index.Index) (noun: Noun) (input: string) : Ref list =
        let all = cands index noun
        // a qualifier that matches nothing (`storefront_content_cms/ContentCms`: an id slug typed as the system) must not
        // hide the names that are close: fall back to every candidate, ranked by the last part typed
        let scoped = match scope noun input all |> snd with [] -> all | some -> some
        let typed = (match input.LastIndexOf '/' with -1 -> input | i -> input.Substring(i + 1))
        scoped
        |> List.map (fun c -> c.Ref, similarity typed c.Ref.Name)
        |> List.filter (fun (_, s) -> s >= SuggestionThreshold)
        |> List.sortBy (fun (r, s) -> -s, lower r.Name, r.Id)
        |> List.truncate MaxSuggestions
        |> List.map fst

    /// The id prefix the index gives entities of the noun (`app:`, `sys:`, `type:`); owners have no ids.
    let private idPrefixOf (noun: Noun) =
        match noun with
        | Noun.App -> Some "app:"
        | Noun.System -> Some "sys:"
        | Noun.Type -> Some "type:"
        | Noun.Owner | Noun.Repo -> None

    /// An id typed without its kind prefix (`ordering_orders_db` for `app:ordering_orders_db`): the whole slug, never a
    /// prefix of it, and only an entity of the noun's kind.
    let private byBareId (index: Index.Index) (noun: Noun) (input: string) : Ref option =
        match idPrefixOf noun with
        | Some p when input <> "" && not (input.Contains "/") ->
            Map.tryFind (p + input) index.ById
            |> Option.filter (fun e -> Some e.Kind = entityKindOf noun)
            |> Option.map refOfEntity
        | _ -> None

    let private elsewhere (index: Index.Index) (noun: Noun) (input: string) : Ref list =
        let q = lower input
        Noun.all
        |> List.filter (fun n -> n <> noun)
        |> List.collect (fun n -> cands index n |> List.filter (fun c -> lower c.Ref.Name = q) |> List.map (fun c -> c.Ref))
        |> List.truncate MaxSuggestions

    /// Resolve `name` to one thing of the noun's kind. A full id matches exactly (the kind prefix may be left off, but a
    /// name that matches exactly, or for types by the end of its full name, takes priority over a bare id, and a bare id
    /// over a mere prefix match); otherwise the name is compared ignoring
    /// case at the first tier with a match (exact name, then for types a suffix of the full name, then a prefix), after
    /// an optional `System/App` qualification. One match wins; several at the same tier are `Ambiguous`.
    let resolve (index: Index.Index) (noun: Noun) (name: string) : Resolution =
        let input = name.Trim()
        let byId =
            match noun, Map.tryFind input index.ById with
            | (Noun.Owner | Noun.Repo), _ -> None
            | _, Some e when Some e.Kind = entityKindOf noun -> Some (refOfEntity e)
            | _ -> None
        match byId with
        | Some r -> Found r
        | None ->
            let all = cands index noun
            let typed, scoped = scope noun input all
            let q = lower typed
            let tiered = if q = "" then [] else scoped |> List.choose (fun c -> tierOf noun q c |> Option.map (fun t -> t, c))
            match tiered with
            | [] ->
                match byBareId index noun input with
                | Some r -> Found r
                | None -> NotFound { Input = input; Noun = noun; Suggestions = suggest index noun input; Elsewhere = elsewhere index noun input }
            | _ ->
                let best = tiered |> List.map fst |> List.min
                let viaId = if best >= 2 then byBareId index noun input else None
                match viaId, tiered |> List.filter (fun (t, _) -> t = best) |> List.map (fun (_, c) -> c.Ref) with
                | Some r, _ -> Found r
                | None, [ one ] -> Found one
                | None, many -> Ambiguous (disambiguate many)

    // ------------------------------------------------------------------------------------------ no noun given

    let private hasExactName (input: string) (r: Ref) = lower r.Name = lower input || lower r.Id = lower input || lower r.Qualified = lower input

    /// `input` is the id of `r` without its kind prefix.
    let private isBareId (input: string) (r: Ref) =
        match r.Id.IndexOf ':' with
        | -1 -> false
        | i -> r.Id.Substring(i + 1) = input

    /// Like `resolve`, but the kind is not told: tries each of `nouns` (in the order given). Exactly one kind with a `Found`
    /// and no other kind with any candidate wins. A name that is also the exact name of something in only one kind is
    /// read as that kind (a system `Billing` beats an app `BillingApi` that merely starts with it). A name found in
    /// several kinds, or ambiguous within one, is `Ambiguous` with every candidate (each `Ref` carries its `Kind` and the
    /// `Qualified` form to type with it). Nothing found is `NotFound` with the closest names across all the kinds
    /// (best first, at most `MaxSuggestions`; `Missing.Noun` is the first of `nouns`).
    let resolveAmong (nouns: Noun list) (index: Index.Index) (name: string) : Resolution =
        let input = name.Trim()
        let results = nouns |> List.map (fun n -> n, resolve index n input)
        let hits =
            results
            |> List.choose (fun (n, r) ->
                match r with
                | Found x -> Some (n, [ x ])
                | Ambiguous xs -> Some (n, xs)
                | NotFound _ -> None)
        let hits =
            // an exact name beats prefix matches in other kinds; when several kinds match exactly (an app and its main
            // type often share a name) the first kind in `nouns` order wins, and `entity` reaches the others
            // an exact name beats a bare id, which beats prefix matches
            let exactBy test = hits |> List.filter (fun (_, refs) -> refs |> List.exists test)
            match exactBy (hasExactName input) with
            | [] ->
                match exactBy (isBareId input) with
                | [] -> hits
                | bare when hits.Length > 1 -> [ List.head bare ]
                | _ -> hits
            | exact when hits.Length > 1 -> [ List.head exact ]
            | _ -> hits
        match hits with
        | [] ->
            let typed = (match input.LastIndexOf '/' with -1 -> input | i -> input.Substring(i + 1))
            let suggestions =
                nouns
                |> List.collect (fun n -> suggest index n input)
                |> List.sortBy (fun r -> -(similarity typed r.Name), lower r.Name, r.Id)
                |> List.truncate MaxSuggestions
            NotFound { Input = input; Noun = (match nouns with n :: _ -> n | [] -> Noun.App); Suggestions = suggestions; Elsewhere = [] }
        | [ (_, [ one ]) ] -> Found one
        | many ->
            many
            |> List.collect snd
            |> List.sortBy (fun r -> nouns |> List.findIndex (fun n -> Noun.name n = r.Kind), lower r.Qualified, r.Id)
            |> Ambiguous

    /// `resolveAmong` over every kind: app, system, owner, repo, type.
    let resolveAny (index: Index.Index) (name: string) : Resolution =
        resolveAmong [ Noun.App; Noun.System; Noun.Owner; Noun.Repo; Noun.Type ] index name
