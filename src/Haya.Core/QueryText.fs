namespace Haya.Core

open Flexi.Json

/// Renders the results of `Query` (and `Resolve`) as text for a person (`Human`), text for an agent (`Compact`, the
/// format the PoC measured) or JSON for a script (`Json`, a stable contract with `"schema": 1`). Plain text only: no ANSI,
/// no index header (a caller adds `Compact.header` or notes staleness on stderr). Free of reflection, so it compiles
/// under Fable.
module QueryText =

    module J = Index.Json

    /// The version of the JSON every `Json` function writes.
    [<Literal>]
    let SchemaVersion = 1

    // ------------------------------------------------------------------------------------------ shared

    let private plural (n: int) (one: string) (many: string) = if n = 1 then $"{n} {one}" else $"{n} {many}"

    let private nApps (n: int) = plural n "app" "apps"

    let private nEdges (n: int) = plural n "edge" "edges"

    let private commas (xs: string list) = String.concat ", " xs

    /// The line after the system rows of `ls` for the code no app reaches (ADR038).
    let private unplacedLine (t: Analysis.CodeTotals) =
        let types = plural t.Types "type" "types"
        $"unplaced: {types}, {t.Total.Lloc} lines of code (in shared projects no app reaches)"

    // ---- code metrics (ADR038). Rounded by hand (floor of x + 0.5), not with a format or `Math.Round`: .NET and JavaScript round halves
    // differently and format with the culture, and the two CLIs must print the same text.

    let oneDecimal (x: float) =
        let tenths = int (System.Math.Floor (x * 10.0 + 0.5))
        let whole = tenths / 10
        let fraction = tenths - whole * 10
        string whole + "." + string fraction

    let percentOf (x: float) = string (int (System.Math.Floor (x * 100.0 + 0.5))) + "%"

    let orDash (x: float option) = match x with Some v -> oneDecimal v | None -> "-"

    /// One class: `120 lines (88 of code), cc 14, cognitive 9, 7 methods (worst: cc 5, cognitive 4)`.
    let private metricsLine (m: Analysis.CodeMetrics) =
        let methods = plural m.Methods "method" "methods"
        $"{m.Loc} lines ({m.Lloc} of code), cc {m.Cc}, cognitive {m.CogC}, {methods} (worst: cc {m.MaxCc}, cognitive {m.MaxCogC})"

    /// The rows `show` and the site print for the roll-up of an app or a system (ADR038).
    let totalsRows (t: Analysis.CodeTotals) : (string * string) list =
        let shares =
            match Analysis.Totals.annotatedShareOfTypes t, Analysis.Totals.annotatedShareOfLloc t with
            | Some a, Some b -> percentOf a + " of types, " + percentOf b + " of lines"
            | _ -> "-"
        let types = plural t.Types "type" "types"
        [ "Code", $"{types} ({t.AnnotatedTypes} annotated), {t.Total.Lloc} lines of code"
          "Complexity", $"cc {t.Total.Cc}, cognitive {t.Total.CogC}"
          "Per method", $"cc {orDash (Analysis.Totals.typicalCc t)}, cognitive {orDash (Analysis.Totals.typicalCogC t)} (worst: cc {t.Total.MaxCc}, cognitive {t.Total.MaxCogC})"
          "Density", $"cc {orDash (Analysis.Totals.densityCc t)}, cognitive {orDash (Analysis.Totals.densityCogC t)} per 100 lines"
          "Annotated", shares ]

    /// The rows `show` prints for an entity's code metrics: a type has its own, an app or a system the roll-up over its types.
    let private metricsRows (e: Index.Entity) : (string * string) list =
        match e.Kind with
        | Index.Type ->
            match e.Metrics with
            | Some m -> [ "Metrics", metricsLine m ]
            | None -> []
        | Index.App | Index.System ->
            match e.Totals with
            | Some t -> totalsRows t
            | None -> []
        | _ -> []

    let private location (source: string) (line: int) =
        if source = "" then "" elif line > 0 then $"{source}:{line}" else source

    let private quoted (s: string) = if s = "" then "" else $"\"{s}\""

    /// ` "label"` or "".
    let private labelOf (l: Index.Link) = if l.Label = "" then "" else " " + quoted l.Label

    /// The responsibilities a link names (ADR045): `uses` ones for a call out, `serves` for a call in. "" when it names none.
    let private responsibilitiesOf (l: Index.Link) =
        if l.Responsibilities.IsEmpty then ""
        else (if l.Direction = "upstream" then "serves: " else "responsibilities used: ") + String.concat ", " l.Responsibilities

    /// The responsibilities the collaborator links of an entity name, split by direction (what it uses, what it serves), without
    /// duplicates, in link order.
    let private linkResponsibilities (links: Index.Link list) =
        let named = links |> List.filter (fun l -> l.Kind = Index.Collaborates)
        let texts (xs: Index.Link list) = xs |> List.collect (_.Responsibilities) |> List.distinct
        texts (named |> List.filter (fun l -> l.Direction <> "upstream")), texts (named |> List.filter (fun l -> l.Direction = "upstream"))

    /// What a collaboration is said to carry: `publishes "label"`, `consumes "label"`, or just `"label"` (ADR030).
    let private whatOf (l: Index.Link) = [ l.Interaction; quoted l.Label ] |> List.filter (fun c -> c <> "") |> String.concat " "

    /// The trailing line of an `impact --through-events` that met queue links it cannot follow (ADR030), or [].
    let private unmarkedNote (i: Index.Impact) =
        if i.UnmarkedQueueLinks = 0 then []
        else
            let n, say = if i.UnmarkedQueueLinks = 1 then "1 collaboration", "says" else $"{i.UnmarkedQueueLinks} collaborations", "say"
            [ $"Note: {n} with a queue {say} neither publishes nor consumes, so events were not followed through them. Add Interaction = Interaction.Publishes or Interaction.Consumes to the collaborator (interaction: Interaction.Publishes in TypeScript)." ]

    let private nonProduction (lifecycle: string) = lifecycle <> "" && lifecycle.ToLowerInvariant() <> "production"

    let private memberLine (m: Analysis.Member) =
        let kind =
            match m.Kind with
            | Analysis.MemberKind.Method -> "method"
            | Analysis.MemberKind.Property -> "property"
            | Analysis.MemberKind.Field -> "field"
            | _ -> "event"
        match m.Kind with
        | Analysis.MemberKind.Method ->
            let ps = m.Parameters |> List.map (fun p -> $"{p.Type} {p.Name}") |> String.concat ", "
            $"{kind} {m.Name}({ps}): {m.Type}"
        | _ -> $"{kind} {m.Name}: {m.Type}"

    let private constructorLine (ps: Analysis.Parameter list) =
        "(" + (ps |> List.map (fun p -> $"{p.Type} {p.Name}") |> String.concat ", ") + ")"

    let private owner (name: string) = if name = "" then "(unknown)" else name

    /// The text for a resolution that did not find one thing (`Found` is "").
    let private candidateName (r: Resolve.Ref) = if r.Qualified = "" then r.Name else r.Qualified

    let private shellQuote (s: string) = if s.Contains " " then $"\"{s}\"" else s

    let private article (word: string) = if word.StartsWith "a" || word.StartsWith "e" || word.StartsWith "o" then "an" else "a"

    let private missingText (m: Resolve.Missing) : string =
        let noun = Resolve.Noun.name m.Noun
        let elsewhere =
            m.Elsewhere
            |> List.map (fun r -> $"There is {article r.Kind} {r.Kind} '{r.Name}': haya {r.Kind} show {shellQuote (candidateName r)}")
        let didYouMean =
            if m.Suggestions.IsEmpty then []
            else "Did you mean:" :: (m.Suggestions |> List.map (fun r -> "  " + candidateName r))
        (($"No {noun} '{m.Input}'." :: elsewhere) @ didYouMean) |> String.concat "\n"

    /// The message for a name that did not resolve to one thing: what was missed with suggestions of the same kind and an
    /// exact match of another kind, or the several matches to choose from with the form to copy. "" for `Found`.
    let resolutionText (noun: Resolve.Noun) (input: string) (r: Resolve.Resolution) : string =
        match r with
        | Resolve.Found _ -> ""
        | Resolve.NotFound m -> missingText m
        | Resolve.Ambiguous many ->
            let n = Resolve.Noun.name noun
            let head = $"Ambiguous: '{input}' matches {many.Length} {n}s. Use one of:"
            head :: (many |> List.map (fun r -> "  " + candidateName r)) |> String.concat "\n"

    // ------------------------------------------------------------------------------------------ Human

    /// Text for a person: names, not ids (unless `Ids`), aligned columns, `file:line` for types.
    module Human =

        type Options = { Ids: bool }

        let defaults : Options = { Ids = false }

        let private summary (s: string) = Index.Text.short 80 s

        /// Rows aligned in columns of three spaces, trailing spaces removed.
        let private table (rows: string list list) : string list =
            let columns = rows |> List.fold (fun n r -> max n r.Length) 0
            let widths =
                [ for c in 0 .. columns - 2 ->
                    rows |> List.fold (fun w r -> if c < r.Length then max w r[c].Length else w) 0 ]
            rows
            |> List.map (fun r ->
                r
                |> List.mapi (fun i cell -> if i < widths.Length then cell.PadRight widths[i] else cell)
                |> String.concat "   "
                |> fun s -> s.TrimEnd())

        let private indent (lines: string list) = lines |> List.map (fun l -> "  " + l)

        let private section (title: string) (lines: string list) = title :: indent lines

        let private fields (pairs: (string * string) list) =
            pairs |> List.filter (fun (_, v) -> v <> "") |> List.map (fun (k, v) -> k.PadRight 12 + v)

        let private blocks (bs: string list list) =
            bs |> List.filter (fun b -> not b.IsEmpty) |> List.map (String.concat "\n") |> String.concat "\n\n"

        let private idCell (o: Options) (id: string) = if o.Ids then [ id ] else []

        /// `Name (System)` for an app, `Name (App)` for a type, the name otherwise.
        let private display (e: Index.Entity) =
            match e.Kind with
            | Index.App -> if e.System = "" then e.Name else $"{e.Name} ({e.System})"
            | Index.Type -> if e.App = "" then e.Name else $"{e.Name} ({e.App})"
            | Index.User ->
                let what = (match e.AppKind with "Agent" -> "agent" | "MobileApp" -> "mobile app" | _ -> "person")
                $"{e.Name} ({what})"
            | _ -> e.Name

        let private refDisplay (r: Resolve.Ref) =
            match r.Kind with
            | "app" -> if r.System = "" then r.Name else $"{r.Name} ({r.System})"
            | "type" -> if r.App = "" then r.Name else $"{r.Name} ({r.App})"
            | "user" -> $"{r.Name} (user)"
            | _ -> r.Name

        let private detailCells (l: Index.Link) =
            match l.Kind with
            | Index.Collaborates -> [ [ whatOf l; (let r = responsibilitiesOf l in if r = "" then "" else "(" + r + ")") ] |> List.filter (fun c -> c <> "") |> String.concat " "; l.Protocol ]
            | Index.Uses -> [ (if l.Via.IsEmpty then "" else "via " + String.concat " → " l.Via) ]
            | k -> [ Index.LinkKind.name k ]

        let private edgeRows (o: Options) (xs: (Index.Link * Index.Entity) list) =
            xs |> List.map (fun (l, e) -> idCell o e.Id @ [ display e ] @ detailCells l)

        let private edgeSection (o: Options) (title: string) (xs: (Index.Link * Index.Entity) list) =
            section $"{title} ({xs.Length})" (table (edgeRows o xs))

        let private rollupRows (o: Options) (rs: Query.Rollup list) =
            rs |> List.map (fun r -> idCell o r.Other.Id @ [ refDisplay r.Other; nEdges r.Count ])

        let private rollupSection (o: Options) (title: string) (rs: Query.Rollup list) =
            section $"{title} ({rs.Length})" (table (rollupRows o rs))

        /// The metric cells of an app or system row (ADR038): density, worst method, annotated share. `-` when not measured.
        let private metricCells (r: Query.Row) =
            match r.Totals with
            | Some t ->
                [ "cog/100 " + orDash (Analysis.Totals.densityCogC t)
                  $"worst {t.Total.MaxCogC}"
                  "annotated " + (match Analysis.Totals.annotatedShareOfLloc t with Some x -> percentOf x | None -> "-") ]
            | None -> [ "-"; "-"; "-" ]

        /// Rows aligned in columns. With `withMetrics`, apps and systems get the metric columns when any row on the page has
        /// totals (so a page with none is as it always was).
        let private rowLineWith (withMetrics: bool) (o: Options) (noun: Resolve.Noun) (rows: Query.Row list) : string list =
            let metrics = withMetrics && rows |> List.exists (fun r -> r.Totals.IsSome)
            rows
            |> List.map (fun (r: Query.Row) ->
                let name = if r.Kind = "app" && nonProduction r.Lifecycle then $"{r.Name} [{r.Lifecycle}]" else r.Name
                let measured = if metrics then metricCells r else []
                let cells =
                    match noun with
                    | Resolve.Noun.System -> [ name; plural r.Apps "app" "apps" ] @ measured @ [ summary r.Summary ]
                    | Resolve.Noun.App ->
                        let links =
                            match r.Connections with
                            | Some c -> $"uses {c.Uses} · used-by {c.UsedBy} · users {c.Users}"
                            | None -> ""
                        let uses = match r.UsesNames with Some ns -> [ "-> " + (if ns.IsEmpty then "(nothing)" else commas ns) ] | None -> []
                        [ name; r.Owner; links ] @ measured @ [ summary r.Summary ] @ uses
                    | Resolve.Noun.Owner -> [ name; plural r.Apps "app" "apps"; String.concat ", " r.Systems ]
                    | Resolve.Noun.Repo ->
                        [ name; plural r.Apps "app" "apps"; String.concat ", " r.Systems ]
                        @ (if RepositorySettings.isUrl r.Id then [ r.Id ] else [])
                    | Resolve.Noun.Type ->
                        [ name; [ r.System; r.App ] |> List.filter (fun s -> s <> "") |> String.concat "/"; location r.Source r.Line ]
                idCell o r.Id @ cells)
            |> table

        let private rowLine : Options -> Resolve.Noun -> Query.Row list -> string list = rowLineWith true

        /// `ls`: one line per row, then a note when more remain.
        let ls (o: Options) (page: Query.Page) : string =
            let noun = Resolve.Noun.name page.Noun
            if page.Rows.IsEmpty then
                if page.Total > 0 then $"No more {noun}s: there are {page.Total}, starting at --offset {page.Offset}."
                else $"No {noun}s match."
            else
                let lines = rowLine o page.Noun page.Rows
                let remaining = page.Total - page.Offset - page.Rows.Length
                let tail =
                    if remaining > 0 then
                        [ ""; $"({page.Offset + 1}-{page.Offset + page.Rows.Length} of {page.Total}; --offset {page.Offset + page.Rows.Length} for more)" ]
                    else []
                // the code no app reaches follows the system rows (ADR038), before the note about more pages
                let unplaced = match page.Unplaced with Some t -> [ ""; unplacedLine t ] | None -> []
                lines @ unplaced @ tail |> String.concat "\n"

        let private appRows (o: Options) (apps: Query.Row list) = rowLineWith false o Resolve.Noun.App apps

        let private lifecycleCounts (xs: (string * int) list) =
            xs |> List.map (fun (v, n) -> $"{v} {n}") |> String.concat ", "

        let private tierCounts (xs: (string * int) list) =
            xs |> List.map (fun (v, n) -> $"{v}: {nApps n}") |> String.concat ", "

        /// `show`: the headline, the facts, then what it uses and is used by. A type shows everything: responsibilities,
        /// constructors, members, both dependency lists, collaborators and where it is.
        let show (o: Options) (s: Query.Show) : string =
            let title kind where = $"{s.Ref.Name}  ·  {kind}{where}" 
            match s.Entity, s.Owner with
            | _, None when s.Repo.IsSome ->
                let repo = s.Repo.Value
                let head = [ title "repo" "" ]
                let facts =
                    fields
                        [ "Url", (if RepositorySettings.isUrl repo.Url then repo.Url else "")
                          "Systems", String.concat ", " repo.Systems
                          "Owners", String.concat ", " repo.Owners
                          "Lifecycle", lifecycleCounts repo.ByLifecycle
                          "Tier", tierCounts repo.ByTier ]
                let apps = section $"Apps ({s.Apps.Length})" (appRows o s.Apps)
                let types = fields [ "Types", (if s.TypeCount > 0 then string s.TypeCount else "") ]
                blocks
                    [ head
                      facts
                      apps @ types
                      rollupSection o "Used by" s.UsedByRollup @ rollupSection o "Uses" s.UsesRollup ]
            | _, Some owner ->
                let head = [ title "owner" "" ]
                let facts =
                    fields
                        [ "Systems", String.concat ", " owner.Systems
                          "Lifecycle", lifecycleCounts owner.ByLifecycle
                          "Tier", tierCounts owner.ByTier ]
                let apps = section $"Apps ({s.Apps.Length})" (appRows o s.Apps)
                let types = fields [ "Types", (if s.TypeCount > 0 then string s.TypeCount else "") ]
                blocks
                    [ head
                      facts
                      apps @ types
                      rollupSection o "Used by" s.UsedByRollup @ rollupSection o "Uses" s.UsesRollup ]
            | Some e, _ ->
                match e.Kind with
                | Index.System ->
                    blocks
                        [ [ title "system" "" ] @ (if e.Summary = "" then [] else [ summary e.Summary ])
                          fields [ "Owners", String.concat ", " s.Owners ]
                          fields (metricsRows e)
                          section $"Apps ({s.Apps.Length})" (appRows o s.Apps)
                            @ fields [ "Types", (if s.TypeCount > 0 then $"{s.TypeCount}   (haya type ls --system {shellQuote e.Name})" else "") ]
                          rollupSection o "Used by" s.UsedByRollup @ rollupSection o "Uses" s.UsesRollup ]
                | Index.App ->
                    let where = if e.System = "" then "" else $" in {e.System}"
                    let qualified = (Resolve.refOfEntity e).Qualified
                    blocks
                        [ [ title "app" where ] @ (if e.Summary = "" then [] else [ summary e.Summary ])
                          fields [ "Owner", e.Owner; "Repository", e.Repository; "Tech", e.Tech; "Kind", e.AppKind; "Tier", e.Tier; "Lifecycle", e.Lifecycle ]
                          fields (metricsRows e)
                          (if e.Responsibilities |> List.exists (fun r -> r <> e.Summary) then section "Responsibilities" (e.Responsibilities |> List.map (fun r -> "- " + r)) else [])
                          edgeSection o "Used by" s.UsedBy @ edgeSection o "Uses" s.Uses
                            @ fields [ "Types", $"{s.TypeCount}   (haya type ls --app {shellQuote qualified})" ] ]
                | Index.Type ->
                    let where = [ e.System; e.App ] |> List.filter (fun x -> x <> "") |> String.concat "/"
                    let structure =
                        s.Structure
                        |> List.map (fun (l, other) ->
                            let arrow = if l.From = e.Id then "->" else "<-"
                            idCell o other.Id @ [ $"{arrow} {Index.LinkKind.name l.Kind}"; display other ])
                    blocks
                        [ [ title "type" (if where = "" then "" else $" in {where}") ] @ (if e.Summary = "" then [] else [ summary e.Summary ])
                          fields
                              [ "Source", location e.Source e.Line
                                "Full name", (if e.FullName <> e.Name then e.FullName else "")
                                "Owner", e.Owner
                                "Annotated", (if e.Annotated then "yes" else "no")
                                "Important", (if e.Important then "yes" else "")
                                "Important for", String.concat ", " e.NoteworthyFor
                                "Responsibilities used", String.concat ", " (fst (linkResponsibilities (s.Links.Out |> List.map fst)))
                                "Serves", String.concat ", " (snd (linkResponsibilities (s.Links.Out |> List.map fst))) ]
                          fields (metricsRows e)
                          (if e.Responsibilities.IsEmpty then [] else section "Responsibilities" (e.Responsibilities |> List.map (fun r -> "- " + r)))
                          (if e.Constructors.IsEmpty then [] else section "Constructors" (e.Constructors |> List.map constructorLine))
                          (if e.Members.IsEmpty then [] else section "Members" (e.Members |> List.map memberLine))
                          edgeSection o "Used by" s.UsedBy @ edgeSection o "Uses" s.Uses
                          (if s.Collaborators.IsEmpty then [] else edgeSection o "Collaborators" s.Collaborators)
                          (if structure.IsEmpty then [] else section $"Related types ({structure.Length})" (table structure)) ]
                | _ ->
                    blocks
                        [ [ title (Index.EntityKind.name e.Kind) "" ]
                          edgeSection o "Used by" s.UsedBy @ edgeSection o "Uses" s.Uses ]
            | None, None -> title "unknown" ""

        type private Node = { Text: string; Kids: Node list }

        let rec private drawNodes (prefix: string) (nodes: Node list) : string list =
            nodes
            |> List.mapi (fun i n ->
                let last = i = nodes.Length - 1
                let connector = if last then "└── " else "├── "
                let next = prefix + (if last then "    " else "│   ")
                (prefix + connector + n.Text) :: drawNodes next n.Kids)
            |> List.concat

        let rec private branchNode (o: Options) (b: Index.Branch) : Node =
            let cells = idCell o b.Entity.Id @ [ display b.Entity ] @ detailCells b.Link
            { Text = cells |> List.filter (fun c -> c <> "") |> String.concat "   "
              Kids = b.Children |> List.map (branchNode o) }

        let private rollupNode (o: Options) (expanded: bool) (r: Query.Rollup) : Node =
            let kids =
                r.Edges
                |> List.map (fun e ->
                    let label = [ whatOf e.Link; e.Link.Protocol ] |> List.filter (fun c -> c <> "")
                    { Text = ([ $"{refDisplay e.From} -> {refDisplay e.To}" ] @ label) |> String.concat "   "; Kids = [] })
            { Text = (if expanded then (idCell o r.Other.Id @ [ refDisplay r.Other ]) else idCell o r.Other.Id @ [ refDisplay r.Other; nEdges r.Count ]) |> String.concat "   "
              Kids = kids }

        /// `uses` and `used-by`: a tree of what the root uses or is used by; for a system, owner or repo the edges of its
        /// apps rolled up (with edge counts, or the edges themselves under `--expand`).
        let relation (o: Options) (r: Query.Relation) : string =
            let rolled = r.Root.Kind = "owner" || r.Root.Kind = "repo" || (match r.RootEntity with Some e -> e.Kind = Index.System | None -> false)
            let nodes =
                if rolled then r.Rollups |> List.map (rollupNode o r.Expanded)
                else r.Branches |> List.map (branchNode o)
            let none = if r.Way = Index.In then "(not used by anything)" else "(uses nothing)"
            if nodes.IsEmpty then r.Root.Name + "\n  " + none
            else r.Root.Name :: drawNodes "" nodes |> String.concat "\n"

        /// `impact`: the headline count, each affected app with why, then the teams.
        let impact (o: Options) (i: Index.Impact) : string =
            let teams = i.Teams.Length
            let teamCount = plural teams "team" "teams"
            let users = i.Users |> List.map (fun u -> $"{u.User.Name} ({u.User.AppKind})")
            let userCount = plural users.Length "user" "users"
            let usedBy = if users.IsEmpty then "" else $"; used by {userCount}: {commas users}"
            let head = $"If {i.Root.Name} goes down: {nApps i.Affected.Length}, {teamCount} affected{usedBy}"
            let usersLine =
                if i.Users.IsEmpty then []
                else [ "Users: " + (i.Users |> List.map (fun u -> $"{u.User.Name} ({u.User.AppKind}) uses {u.Uses.Name}") |> String.concat "; ") ]
            if i.Affected.IsEmpty then
                if i.Users.IsEmpty then String.concat "\n\n" ((head + "\n\nNothing depends on it.") :: unmarkedNote i) else String.concat "\n\n" (head :: usersLine @ unmarkedNote i)
            else
                let rows =
                    i.Affected
                    |> List.map (fun a ->
                        let e = a.Entity
                        let why =
                            match a.Queue with
                            | Some q -> $"consumes {q.Name}{labelOf a.Link} from {a.Needs.Name}"
                            | None -> $"needs {a.Needs.Name}{labelOf a.Link}"
                        idCell o e.Id @ [ e.Name; owner e.Owner; (if a.Hop = 1 then "directly" else $"hop {a.Hop}"); why ])
                let teamsLine =
                    "Teams: " + (i.Teams |> List.map (fun (t, apps) -> $"{t} ({commas apps})") |> String.concat "; ")
                String.concat "\n\n" ([ head; (table rows |> indent |> String.concat "\n"); teamsLine ] @ usersLine @ unmarkedNote i)

        /// `find`: apps, systems, owners and repos, then the top types and how to list the rest.
        let find (o: Options) (f: Query.FindResult) : string =
            let heading (title: string) (g: Query.Group) =
                if g.Total > g.Rows.Length then $"{title} ({g.Rows.Length} of {g.Total})" else title
            let part (title: string) (noun: Resolve.Noun) (g: Query.Group) =
                if g.Rows.IsEmpty then [] else section (heading title g) (rowLine o noun g.Rows)
            let types =
                if f.Types.Rows.IsEmpty then []
                else
                    section "Types" (rowLine o Resolve.Noun.Type f.Types.Rows)
                    @ (if f.TypesMore > 0 then [ $"  ({f.TypesMore} more, haya type ls {f.TypesScope} for all)" ] else [])
            let all =
                [ part "Apps" Resolve.Noun.App f.Apps
                  part "Systems" Resolve.Noun.System f.Systems
                  part "Owners" Resolve.Noun.Owner f.Owners
                  part "Repos" Resolve.Noun.Repo f.Repos
                  types ]
            let terms = String.concat " " f.Terms
            if all |> List.forall List.isEmpty then $"No matches for '{terms}'."
            else blocks all

    // ------------------------------------------------------------------------------------------ Compact

    /// The PoC's format for an agent: one line per hit with its id, `->` and `<-` link lines, counts. Whatever is not
    /// the answer is left to the caller (`header`).
    module Compact =

        /// `haya index · 3m ago · 997 entities`, for a caller to put first.
        let header (age: string) (entities: int) = $"haya index · {age} · {entities} entities"

        let private headlineOf (e: Index.Entity) =
            let summary = if e.Summary = "" then "" else " — " + Index.Text.short 80 e.Summary
            let lifecycle = if e.Kind = Index.App && nonProduction e.Lifecycle then $" [{e.Lifecycle}]" else ""
            $"{e.Id}  {Index.EntityKind.name e.Kind}  {e.Name}{lifecycle}{summary}"

        let private rowLine (r: Query.Row) =
            let summary = if r.Summary = "" then "" else " — " + Index.Text.short 80 r.Summary
            let lifecycle = if r.Kind = "app" && nonProduction r.Lifecycle then $" [{r.Lifecycle}]" else ""
            let id = if r.Kind = "owner" then "owner:" + r.Name else r.Id
            let loc = location r.Source r.Line
            let more =
                match r.Kind with
                | "owner" -> $"  {nApps r.Apps}"
                | "repo" -> $"  {nApps r.Apps}"
                | "system" -> $"  {nApps r.Apps}"
                | _ -> ""
            // counts sit before the summary so that a long summary never pushes them out of a clipped line
            let links =
                match r.Connections with
                | Some c -> $" uses {c.Uses} used-by {c.UsedBy} users {c.Users}"
                | None -> ""
            // so does the code metrics segment (ADR038): `cog/100 1.4 worst 3 types 7`, nothing when not measured
            let metrics =
                match r.Totals with
                | Some t -> $" cog/100 {orDash (Analysis.Totals.densityCogC t)} worst {t.Total.MaxCogC} types {t.Types}"
                | None -> ""
            // edges (ADR032) end the line, after the summary: one row per app stays greppable and the names are the tail
            let edges =
                match r.UsesNames with
                | Some ns -> " -> " + (if ns.IsEmpty then "(nothing)" else String.concat ", " ns)
                | None -> ""
            $"{id}  {r.Kind}  {r.Name}{lifecycle}{links}{metrics}{summary}{more}" + (if loc = "" then "" else "  " + loc) + edges

        /// One line per row; a hint to page when more remain.
        let ls (page: Query.Page) : string =
            let remaining = page.Total - page.Offset - page.Rows.Length
            let tail =
                if page.Rows.IsEmpty then [ "No matches." ]
                elif remaining > 0 then
                    [ $"... {remaining} more of {page.Total}. Next page: --offset {page.Offset + page.Rows.Length}. Narrow with a filter (--system, --owner, --lifecycle, ...)." ]
                else []
            let unplaced = match page.Unplaced with Some t when not page.Rows.IsEmpty -> [ unplacedLine t ] | _ -> []
            (page.Rows |> List.map rowLine) @ unplaced @ tail |> String.concat "\n"

        /// Apps, systems and owners, then the top types.
        let find (f: Query.FindResult) : string =
            let lines = (f.Apps.Rows @ f.Systems.Rows @ f.Owners.Rows @ f.Repos.Rows @ f.Types.Rows) |> List.map rowLine
            let more = if f.TypesMore > 0 then [ $"... {f.TypesMore} more types. All of them: haya type ls {f.TypesScope}" ] else []
            if lines.IsEmpty then "No matches." else lines @ more |> String.concat "\n"

        let private linkText (l: Index.Link) =
            match l.Kind with
            | Index.Uses -> if l.Via.IsEmpty then "uses" else "uses via " + String.concat " → " l.Via
            | Index.Collaborates ->
                let label = if l.Label = "" then "" else $" \"{l.Label}\""
                let protocol = if l.Protocol = "" then "" else $" [{l.Protocol}]"
                let named = responsibilitiesOf l
                (if l.Interaction = "" then "collaborates" else l.Interaction) + label + protocol + (if named = "" then "" else $" ({named})")
            | k -> Index.LinkKind.name k

        /// The most lines of a `uses` or `used-by` tree.
        [<Literal>]
        let MaxNeighbourLines = 60

        let private counts (xs: (Index.Link * Index.Entity) list) =
            xs
            |> List.countBy (fun (l, _) -> l.Kind)
            |> List.sortBy (fun (k, _) -> Index.LinkKind.rank k)
            |> List.map (fun (k, n) -> $"{Index.LinkKind.name k} {n}")
            |> fun cs -> if cs.IsEmpty then "none" else String.concat ", " cs

        let private rollupLines (title: string) (rs: Query.Rollup list) =
            if rs.IsEmpty then []
            else
                $"{title}:"
                :: (rs |> List.map (fun r -> $"  {r.Other.Kind}  {r.Other.Name}  {nEdges r.Count}"))

        /// Detail of one entity: id, kind, name, location, responsibilities, owner, system, app and counts of links in and
        /// out by kind. `full` also lists members, constructors and the in and out neighbours (depth 1) with their ids.
        let private get (e: Index.Entity) (summary: Index.LinkSummary) (full: bool) : string list =
            let field (name: string) (value: string) = if value = "" then [] else [ $"{name}: {value}" ]
            let loc = location e.Source e.Line
            let neighbourLines (arrow: string) (xs: (Index.Link * Index.Entity) list) =
                let shown = xs |> List.truncate 30
                let more = if xs.Length > shown.Length then [ $"  ... {xs.Length - shown.Length} more" ] else []
                (shown |> List.map (fun (l, o) -> $"  {arrow} {linkText l}  {headlineOf o}")) @ more
            [ yield $"{e.Id}  {Index.EntityKind.name e.Kind}  {e.Name}"
              if e.FullName <> "" && e.FullName <> e.Name then yield! field "name" e.FullName
              yield! field "at" loc
              // an app's own description leads; a summary that is just its first responsibility is not said twice
              if e.Summary <> "" && not (List.contains e.Summary e.Responsibilities) then yield! field "about" e.Summary
              if not e.Responsibilities.IsEmpty then
                  yield "responsibilities:"
                  yield! e.Responsibilities |> List.map (fun r -> "  - " + r)
              yield! field "owner" e.Owner
              yield! field "system" e.System
              yield! field "app" e.App
              yield! field "repository" e.Repository
              yield! field "tech" e.Tech
              yield! field "kind" e.AppKind
              yield! field "tier" e.Tier
              yield! field "lifecycle" e.Lifecycle
              if e.Kind = Index.Type then yield "annotated: " + (if e.Annotated then "yes" else "no")
              if e.Important then yield "important: yes"
              if not e.NoteworthyFor.IsEmpty then yield "important for: " + String.concat ", " e.NoteworthyFor
              let used, serves = linkResponsibilities (summary.Out |> List.map fst)
              if not used.IsEmpty then yield "responsibilities used: " + String.concat ", " used
              if not serves.IsEmpty then yield "serves: " + String.concat ", " serves
              for (k, v) in metricsRows e do yield $"{k.ToLowerInvariant()}: {v}"
              yield $"links out: {counts summary.Out}"
              yield $"links in: {counts summary.In}"
              if full then
                  if not e.Constructors.IsEmpty then
                      yield "constructors:"
                      yield! e.Constructors |> List.map (fun ps -> "  " + constructorLine ps)
                  if not e.Members.IsEmpty then
                      yield "members:"
                      yield! e.Members |> List.map (fun m -> "  " + memberLine m)
                  if not summary.Out.IsEmpty then
                      yield "out:"
                      yield! neighbourLines "->" summary.Out
                  if not summary.In.IsEmpty then
                      yield "in:"
                      yield! neighbourLines "<-" summary.In ]

        /// `show`: concise, or `full` for the members, constructors and neighbours. A system adds its roll-ups; an owner is
        /// its systems, apps and counts.
        let show (full: bool) (s: Query.Show) : string =
            match s.Entity, s.Owner with
            | None, None when s.Repo.IsSome ->
                let r = s.Repo.Value
                let count (xs: (string * int) list) = xs |> List.map (fun (v, n) -> $"{v} {n}") |> String.concat ", "
                [ $"repo:{r.Url}  repo  {r.Name}"
                  if not r.Systems.IsEmpty then $"systems: {commas r.Systems}"
                  if not r.Owners.IsEmpty then $"owners: {commas r.Owners}"
                  $"apps: {r.Apps.Length} ({commas (r.Apps |> List.map (_.Name))})"
                  $"lifecycle: {count r.ByLifecycle}"
                  $"tier: {count r.ByTier}"
                  $"types: {r.Types}"
                  yield! rollupLines "uses (rolled up)" s.UsesRollup
                  yield! rollupLines "used by (rolled up)" s.UsedByRollup ]
                |> String.concat "\n"
            | Some e, _ ->
                get e s.Links full @ rollupLines "uses (rolled up)" s.UsesRollup @ rollupLines "used by (rolled up)" s.UsedByRollup
                |> String.concat "\n"
            | None, Some o ->
                let count (xs: (string * int) list) = xs |> List.map (fun (v, n) -> $"{v} {n}") |> String.concat ", "
                [ $"owner:{o.Name}  owner  {o.Name}"
                  if not o.Systems.IsEmpty then $"systems: {commas o.Systems}"
                  $"apps: {o.Apps.Length} ({commas (o.Apps |> List.map (_.Name))})"
                  $"lifecycle: {count o.ByLifecycle}"
                  $"tier: {count o.ByTier}"
                  $"types: {o.Types}"
                  yield! rollupLines "uses (rolled up)" s.UsesRollup
                  yield! rollupLines "used by (rolled up)" s.UsedByRollup ]
                |> String.concat "\n"
            | None, None -> s.Ref.Id

        /// An indented tree. `->` is a link leaving the parent, `<-` one arriving at it. Capped at about 60 lines. A
        /// system or owner lists its roll-ups.
        let relation (r: Query.Relation) : string =
            let rolled = r.Root.Kind = "owner" || r.Root.Kind = "repo" || (match r.RootEntity with Some e -> e.Kind = Index.System | None -> false)
            let arrow = if r.Way = Index.Out then "->" else "<-"
            let rootLine =
                match r.RootEntity with
                | Some e -> headlineOf e
                | None when r.Root.Kind = "repo" -> $"repo:{r.Root.Id}  repo  {r.Root.Name}"
                | None -> $"owner:{r.Root.Name}  owner  {r.Root.Name}"
            if rolled then
                let rows =
                    r.Rollups
                    |> List.collect (fun x ->
                        $"  {arrow} {x.Other.Kind}  {x.Other.Name}  {nEdges x.Count}"
                        :: (x.Edges |> List.map (fun e -> $"      {e.From.Name} -> {e.To.Name}" + labelOf e.Link + (if e.Link.Protocol = "" then "" else $" [{e.Link.Protocol}]"))))
                rootLine :: (if rows.IsEmpty then [ "  (no links)" ] else rows) |> String.concat "\n"
            else
                let rec lines (indent: int) (b: Index.Branch) : string list =
                    let a = if b.Way = Index.Out then "->" else "<-"
                    let self = String.replicate indent "  " + $"{a} {linkText b.Link}  {headlineOf b.Entity}"
                    self :: (b.Children |> List.collect (lines (indent + 1)))
                let body = r.Branches |> List.collect (lines 1)
                let all = rootLine :: (if body.IsEmpty then [ "  (no links)" ] else body)
                if all.Length <= MaxNeighbourLines then String.concat "\n" all
                else
                    let hidden = all.Length - MaxNeighbourLines
                    let kept = all |> List.truncate MaxNeighbourLines
                    String.concat "\n" (kept @ [ $"... {hidden} more lines. Narrow with --edges <kinds> or --depth 1." ])

        /// `<root> down → N apps, M teams`, the apps by hop (`id  name  owner`), then the teams with their apps.
        let impact (i: Index.Impact) : string =
            let hops = i.Affected |> List.map (_.Hop) |> List.distinct |> List.sort
            let label (l: Index.Link) = if l.Label = "" then "" else $" \"{l.Label}\""
            let userCount = plural i.Users.Length "user" "users"
            let usersCount = if i.Users.IsEmpty then "" else $", {userCount}"
            let header = $"{i.Root.Name} down → {i.Affected.Length} apps, {i.Teams.Length} teams{usersCount}"
            let body =
                [ for h in hops do
                    yield $"hop {h}:"
                    for a in i.Affected do
                        if a.Hop = h then
                            let e = a.Entity
                            match a.Queue with
                            | Some q -> yield $"  {e.Id}  {e.Name}  {owner e.Owner}  consumes {q.Name}{label a.Link} from {a.Needs.Name}"
                            | None -> yield $"  {e.Id}  {e.Name}  {owner e.Owner}  needs {a.Needs.Name}{label a.Link}" ]
            let teams =
                if i.Teams.IsEmpty then []
                else "teams:" :: (i.Teams |> List.map (fun (o, apps) -> "  " + o + ": " + String.concat ", " apps))
            let users =
                if i.Users.IsEmpty then []
                else "users:" :: (i.Users |> List.map (fun u -> $"  {u.User.Id}  {u.User.Name}  {u.User.AppKind}  uses {u.Uses.Name}"))
            let nothing = i.Affected.IsEmpty && i.Users.IsEmpty
            header :: (if nothing then [ "  (nothing depends on it)" ] else body) @ teams @ users @ unmarkedNote i |> String.concat "\n"

    // ------------------------------------------------------------------------------------------ Json

    /// The machine contract: every document starts with `"schema": 1`, carries ids and names and none of the layout,
    /// and leaves empty parts out. `uses` and `usedBy` are the keys for what it uses and what uses it.
    module Json =

        let private optional (name: string) (value: string) = if value = "" then [] else [ name, J.str value ]

        let private document (props: (string * JsonValue) list) : string =
            J.record (("schema", J.int SchemaVersion) :: props) |> Serializer.toJson

        let private refJson (r: Resolve.Ref) =
            J.record
                [ "id", J.str r.Id
                  "kind", J.str r.Kind
                  "name", J.str r.Name
                  yield! optional "qualified" r.Qualified
                  yield! optional "system" r.System
                  yield! optional "app" r.App ]

        let private rowJson (r: Query.Row) =
            J.record
                [ "id", J.str r.Id
                  "kind", J.str r.Kind
                  "name", J.str r.Name
                  yield! optional "qualified" r.Qualified
                  yield! optional "summary" r.Summary
                  yield! optional "system" r.System
                  yield! optional "app" r.App
                  yield! optional "owner" r.Owner
                  yield! optional "lifecycle" r.Lifecycle
                  yield! optional "tier" r.Tier
                  yield! optional "appKind" r.AppKind
                  yield! optional "tech" r.Tech
                  yield! optional "source" r.Source
                  if r.Line > 0 then "line", J.int r.Line
                  match r.Connections with
                  | Some c ->
                      "uses", J.int c.Uses
                      "usedBy", J.int c.UsedBy
                      "users", J.int c.Users
                  | None -> ()
                  match r.UsesNames with
                  | Some ns -> "usesNames", J.strings ns
                  | None -> ()
                  if r.Kind = "system" || r.Kind = "owner" || r.Kind = "repo" then "apps", J.int r.Apps
                  if r.Kind <> "type" then "types", J.int r.Types
                  if not r.Systems.IsEmpty then "systems", J.strings r.Systems
                  // raw sums only (ADR038): a reader derives the averages
                  match r.Totals, r.Metrics with
                  | Some t, _ -> "metrics", Encode.codeTotals t
                  | None, Some m -> "metrics", Encode.codeMetrics m
                  | None, None -> () ]

        /// A link and the entity at its other end, as `{ id, kind, name, ... , link, label, protocol }`.
        let private edgeProps (l: Index.Link) (e: Index.Entity) =
            [ "id", J.str e.Id
              "kind", J.str (Index.EntityKind.name e.Kind)
              "name", J.str e.Name
              yield! optional "system" e.System
              yield! optional "app" e.App
              "link", J.str (Index.LinkKind.name l.Kind)
              yield! optional "label" l.Label
              yield! optional "protocol" l.Protocol
              yield! optional "direction" l.Direction
              yield! optional "interaction" l.Interaction
              if not l.Via.IsEmpty then "via", J.strings l.Via
              if not l.Responsibilities.IsEmpty then "responsibilities", J.strings l.Responsibilities ]

        let private edgeJson (l: Index.Link, e: Index.Entity) = J.record (edgeProps l e)

        let rec private branchJson (b: Index.Branch) =
            J.record
                (edgeProps b.Link b.Entity
                 @ (if b.Children.IsEmpty then [] else [ "children", b.Children |> J.array branchJson ]))

        let private rollupJson (r: Query.Rollup) =
            let edge (e: Query.RollupEdge) =
                J.record
                    [ "from", J.record [ "id", J.str e.From.Id; "name", J.str e.From.Name ]
                      "to", J.record [ "id", J.str e.To.Id; "name", J.str e.To.Name ]
                      yield! optional "label" e.Link.Label
                      yield! optional "interaction" e.Link.Interaction
                      yield! optional "protocol" e.Link.Protocol ]
            J.record
                [ "id", J.str r.Other.Id
                  "kind", J.str r.Other.Kind
                  "name", J.str r.Other.Name
                  "count", J.int r.Count
                  if not r.Edges.IsEmpty then "edges", r.Edges |> J.array edge ]

        let private counts (xs: (string * int) list) =
            xs |> J.array (fun (v, n) -> J.record [ "value", J.str v; "count", J.int n ])

        /// `ls`: `{ schema, noun, total, offset, items }`.
        let ls (page: Query.Page) : string =
            document
                [ "noun", J.str (Resolve.Noun.name page.Noun)
                  "total", J.int page.Total
                  "offset", J.int page.Offset
                  "items", page.Rows |> J.array rowJson
                  match page.Unplaced with
                  | Some t -> "unplaced", Encode.codeTotals t
                  | None -> () ]

        /// `show`: the thing with its facts, `uses` and `usedBy` (edges for an app or type, roll-ups for a system or
        /// owner), a type's `collaborators`, `structure`, `members` and `constructors`.
        let show (s: Query.Show) : string =
            let entityProps =
                match s.Entity with
                | None -> []
                | Some e ->
                    let full = Index.entityJson true e
                    [ yield! optional "description" e.Summary
                      if not e.Responsibilities.IsEmpty then "responsibilities", J.strings e.Responsibilities
                      yield! optional "owner" e.Owner
                      yield! optional "repository" e.Repository
                      yield! optional "tech" e.Tech
                      yield! optional "appKind" e.AppKind
                      yield! optional "tier" e.Tier
                      yield! optional "lifecycle" e.Lifecycle
                      yield! optional "source" e.Source
                      if e.Line > 0 then "line", J.int e.Line
                      if e.Kind = Index.Type then "annotated", JsonValue.Boolean e.Annotated
                      if e.Important then "important", JsonValue.Boolean true
                      if not e.NoteworthyFor.IsEmpty then "noteworthyFor", J.strings e.NoteworthyFor
                      // optional (ADR038): raw values only, the averages are derived from them
                      match e.Metrics, e.Totals with
                      | Some m, _ -> "metrics", Encode.codeMetrics m
                      | None, Some t -> "metrics", Encode.codeTotals t
                      | None, None -> ()
                      if e.Kind = Index.Type && e.FullName <> e.Name then "fullName", J.str e.FullName
                      for key in [ "constructors"; "members" ] do
                          match J.prop key full with
                          | Some v -> key, v
                          | None -> () ]
            let ownerProps =
                match s.Owner with
                | None -> []
                | Some o ->
                    [ "systems", J.strings o.Systems
                      "byLifecycle", counts o.ByLifecycle
                      "byTier", counts o.ByTier ]
            let repoProps =
                match s.Repo with
                | None -> []
                | Some r ->
                    [ yield! optional "url" (if RepositorySettings.isUrl r.Url then r.Url else "")
                      "systems", J.strings r.Systems
                      "byLifecycle", counts r.ByLifecycle
                      "byTier", counts r.ByTier ]
            let isRollup = s.Owner.IsSome || s.Repo.IsSome || (match s.Entity with Some e -> e.Kind = Index.System | None -> false)
            let relations =
                if isRollup then
                    [ "usedBy", s.UsedByRollup |> J.array rollupJson
                      "uses", s.UsesRollup |> J.array rollupJson ]
                else
                    [ "usedBy", s.UsedBy |> J.array edgeJson
                      "uses", s.Uses |> J.array edgeJson ]
            let isType = (match s.Entity with Some e -> e.Kind = Index.Type | None -> false)
            document
                [ "id", J.str s.Ref.Id
                  "kind", J.str s.Ref.Kind
                  "name", J.str s.Ref.Name
                  match s.SystemRef with
                  | Some r -> "system", J.record [ "id", J.str r.Id; "name", J.str r.Name ]
                  | None -> ()
                  match s.AppRef with
                  | Some r -> "app", J.record [ "id", J.str r.Id; "name", J.str r.Name ]
                  | None -> ()
                  yield! entityProps
                  yield! ownerProps
                  yield! repoProps
                  if not s.Apps.IsEmpty then "apps", s.Apps |> J.array rowJson
                  if not s.Owners.IsEmpty then "owners", J.strings s.Owners
                  if s.Ref.Kind <> "type" && s.Ref.Kind <> "user" then "types", J.int s.TypeCount
                  yield! relations
                  if isType then
                      "collaborators", s.Collaborators |> J.array edgeJson
                      "structure", s.Structure |> J.array edgeJson ]

        /// `uses` or `used-by`: `{ schema, root, depth, uses | usedBy: [...] }`.
        let relation (r: Query.Relation) : string =
            let rolled = r.Root.Kind = "owner" || r.Root.Kind = "repo" || (match r.RootEntity with Some e -> e.Kind = Index.System | None -> false)
            let key = if r.Way = Index.In then "usedBy" else "uses"
            document
                [ "root", refJson r.Root
                  "depth", (if r.Depth = Index.AllDepth then J.str "all" else J.int r.Depth)
                  key, (if rolled then r.Rollups |> J.array rollupJson else r.Branches |> J.array branchJson) ]

        /// `impact`: the root, the affected apps with their hop and why, and the teams.
        let impact (i: Index.Impact) : string =
            document
                [ "root", Index.entityJson false i.Root
                  "apps",
                  i.Affected
                  |> J.array (fun a ->
                      J.record
                          [ "hop", J.int a.Hop
                            "entity", Index.entityJson false a.Entity
                            "needs", J.str a.Needs.Id
                            "label", J.str a.Link.Label
                            yield! optional "interaction" a.Link.Interaction
                            match a.Queue with
                            | Some q -> "queue", J.str q.Id
                            | None -> () ])
                  "teams", i.Teams |> J.array (fun (o, apps) -> J.record [ "owner", J.str o; "apps", J.strings apps ])
                  "users",
                  i.Users
                  |> J.array (fun u ->
                      J.record
                          [ "entity", Index.entityJson false u.User
                            "uses", J.str u.Uses.Id ])
                  // `--through-events` only: queue links with no interaction, which the event walk could not follow (ADR030)
                  if i.UnmarkedQueueLinks > 0 then "unmarkedQueueLinks", J.int i.UnmarkedQueueLinks ]

        /// `find`: `{ schema, terms, systems, apps, owners, repos, types, typesScope }`, each group `{ total, items }` and the
        /// types also `more`.
        let find (f: Query.FindResult) : string =
            let group (g: Query.Group) = [ "total", J.int g.Total; "items", g.Rows |> J.array rowJson ]
            document
                [ "terms", J.strings f.Terms
                  "systems", J.record (group f.Systems)
                  "apps", J.record (group f.Apps)
                  "owners", J.record (group f.Owners)
                  "repos", J.record (group f.Repos)
                  "types", J.record (group f.Types @ [ "more", J.int f.TypesMore ])
                  yield! optional "typesScope" f.TypesScope ]

        /// A name that did not resolve: `{ schema, error: "not_found" | "ambiguous", noun, input, candidates,
        /// suggestions, elsewhere }`. None for `Found`.
        let resolution (noun: Resolve.Noun) (input: string) (r: Resolve.Resolution) : string option =
            let refs (xs: Resolve.Ref list) = xs |> J.array refJson
            match r with
            | Resolve.Found _ -> None
            | Resolve.Ambiguous many ->
                Some (document [ "error", J.str "ambiguous"; "noun", J.str (Resolve.Noun.name noun); "input", J.str input; "candidates", refs many ])
            | Resolve.NotFound m ->
                Some (document
                        [ "error", J.str "not_found"
                          "noun", J.str (Resolve.Noun.name noun)
                          "input", J.str input
                          "suggestions", refs m.Suggestions
                          "elsewhere", refs m.Elsewhere ])
