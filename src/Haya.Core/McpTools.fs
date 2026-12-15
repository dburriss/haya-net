namespace Haya.Core

open Flexi.Json

/// The four tools an MCP server offers over the index (`find`, `show`, `relations`, `impact`) as data: name, description
/// and input JSON Schema, and `run` to answer a call. Names are the input (no ids needed), the output is the compact
/// text of `QueryText.Compact` without its `haya index` header, and every answer states what it covers so one call can
/// settle a question. Unresolved or ambiguous names and invalid arguments are answers too (`IsError = true`, with the
/// candidates or the valid values), never exceptions. Pure over an index, no I/O, no System.Text.Json: it compiles under
/// Fable. The transport (JSON-RPC, loading the cache) is the host's business.
///
/// Typical host:
///   `McpTools.tools` for `tools/list`; `McpTools.runWith (IndexStore.ranking store) index name argsJson` for `tools/call`.
module McpTools =

    /// One tool for `tools/list`. `InputSchema` is a JSON Schema (draft 2020-12 subset) document as a string.
    type Tool =
        { Name: string
          Description: string
          InputSchema: string }

    /// What a call came to: the text for the model and whether it is an error (an unresolved name or invalid arguments).
    type ToolResult = { Text: string; IsError: bool }

    // ------------------------------------------------------------------------------------------ the tools

    let private filterProps =
        "\"system\":{\"type\":\"string\"},\"owner\":{\"type\":\"string\"},\"repo\":{\"type\":\"string\",\"description\":\"A repository: its url, org/repo, or the repository name\"},\"lifecycle\":{\"type\":\"string\"},"
        + "\"tier\":{\"type\":\"string\"},\"appKind\":{\"type\":\"string\",\"description\":\"Api, Worker, Service, WebApp, Database, Queue\"},"
        + "\"tech\":{\"type\":\"string\"},\"tag\":{\"type\":\"string\"},\"app\":{\"type\":\"string\",\"description\":\"Types only (entity=type): the app a type is in, App or System/App. Not an app-name filter: find an app by its name in terms, or list a system's apps with system\"}"

    let private entityProp (values: string) =
        "\"entity\":{\"type\":\"string\",\"enum\":[" + values + "],\"description\":\"Kind of thing; omit to try them all\"}"

    let private nameProp = "\"name\":{\"type\":\"string\",\"description\":\"Name as written, or System/App; no id needed\"}"

    let private allEntities = "\"system\",\"app\",\"owner\",\"repo\",\"type\""

    let private sortValues = Query.SortKey.names |> List.map (fun n -> "\"" + n + "\"") |> String.concat ","

    let private find : Tool =
        { Name = "find"
          Description =
            "Search systems, apps, owners (teams), repos and types by name or topic, or list a kind or filter without terms. Ranked rows: id, kind, name, summary, location. "
            + "Each app row carries its direct links: uses N (apps it depends on), used-by N (apps that depend on it), users N (people, mobile apps, agents; not apps). "
            + "unused=true lists apps with used-by 0, noUses=true apps with uses 0, so counting and leaf questions need one call. "
            + "edges=true (entity=app) adds the names each app uses, so a question over every dependency is one call, not one per app. "
            + "sort replaces the ranking: density (cognitive complexity per 100 lines), density-cc, worst (worst method), size (lines of code), types, annotated (share), name; "
            + "metrics list the highest first and unmeasured last (systems and apps; types take size and worst), so sort=density finds the most complex apps. "
            + "The system list also gives the unplaced code no app reaches. "
            + "Filters narrow; entity searches one kind only (type needs app or system)."
          InputSchema =
            "{\"type\":\"object\",\"properties\":{\"terms\":{\"type\":\"string\",\"description\":\"Words to search for; omit to list by entity or filter\"},"
            + entityProp allEntities + "," + filterProps
            + ",\"unused\":{\"type\":\"boolean\",\"description\":\"apps with used-by 0\"},\"noUses\":{\"type\":\"boolean\",\"description\":\"apps with uses 0\"}"
            + ",\"edges\":{\"type\":\"boolean\",\"description\":\"apps: add the names each uses\"}"
            + ",\"sort\":{\"type\":\"string\",\"enum\":[" + sortValues + "],\"description\":\"Order by this instead of relevance\"}"
            + ",\"descending\":{\"type\":\"boolean\",\"description\":\"With sort: true highest first or Z to A, false the other way\"}"
            + ",\"limit\":{\"type\":\"integer\",\"minimum\":1,\"description\":\"Most rows per kind (default 20; 100 when listing without terms)\"}},"
            + "\"required\":[],\"additionalProperties\":false}" }

    let private show : Tool =
        { Name = "show"
          Description =
            "Details of one system, app, owner, repo or type: responsibilities, owner, system, tech, tier, lifecycle, link counts. "
            + "A type adds the responsibilities its links name. "
            + "full adds members and neighbours."
          InputSchema =
            "{\"type\":\"object\",\"properties\":{" + nameProp + "," + entityProp allEntities
            + ",\"full\":{\"type\":\"boolean\"}},\"required\":[\"name\"],\"additionalProperties\":false}" }

    let private relations : Tool =
        { Name = "relations"
          Description =
            "What something uses and what uses it. Apps and types: their links, depth 2 adds the next hop, depth all follows to the end; systems, owners and repos: "
            + "their apps' links rolled up, expand lists the app edges. States how complete the answer is."
          InputSchema =
            "{\"type\":\"object\",\"properties\":{" + nameProp + "," + entityProp allEntities
            + ",\"direction\":{\"type\":\"string\",\"enum\":[\"uses\",\"used-by\",\"both\"],\"description\":\"Default both\"},"
            + "\"depth\":{\"type\":[\"integer\",\"string\"],\"minimum\":1,\"description\":\"Steps to follow: 1 (default), 2, more, or \\\"all\\\" for the whole chain. For the apps and teams a failure reaches use the impact tool\"},"
            + "\"edges\":{\"type\":\"string\",\"description\":\"Link kinds to follow, comma separated: contains, references, inherits, uses, collaborates\"},"
            + "\"expand\":{\"type\":\"boolean\"}},\"required\":[\"name\"],\"additionalProperties\":false}" }

    let private impact : Tool =
        { Name = "impact"
          Description =
            "What is affected when an app or system goes down: dependent apps by hop and the owning teams. "
            + "Lists the requested reading and states the counts of the other, so one call settles it. "
            + "throughEvents also follows events: an app that consumes from a node the down app publishes to is affected too "
            + "(links marked Interaction Publishes and Consumes; a note says when queue links are not marked)."
          InputSchema =
            "{\"type\":\"object\",\"properties\":{" + nameProp + "," + entityProp "\"app\",\"system\""
            + ",\"throughEvents\":{\"type\":\"boolean\",\"description\":\"Follow events from publishers to the consumers of the same queue, broker or app (default false)\"}},"
            + "\"required\":[\"name\"],\"additionalProperties\":false}" }

    /// The tools, for `tools/list`.
    let tools : Tool list = [ find; show; relations; impact ]

    // ------------------------------------------------------------------------------------------ arguments

    type private ResultBuilder() =
        member _.Bind(r: Result<'a, string>, f: 'a -> Result<'b, string>) = Result.bind f r
        member _.Return(x: 'a) : Result<'a, string> = Ok x
        member _.ReturnFrom(r: Result<'a, string>) = r

    let private result = ResultBuilder()

    let private lower (s: string) = s.Trim().ToLowerInvariant()

    type private Args = (string * JsonValue) list

    let private parseArgs (allowed: string list) (tool: string) (json: string) : Result<Args, string> =
        let parsed =
            if json.Trim() = "" then Ok (JsonValue.Record [||])
            else try Ok (JsonValue.Parse json) with e -> Error $"The arguments are not valid JSON: {e.Message}"
        match parsed with
        | Error e -> Error e
        | Ok JsonValue.Null -> Ok []
        | Ok (JsonValue.Record props) ->
            match props |> Array.tryFind (fun (k, _) -> not (List.contains k allowed)) with
            | Some (k, _) ->
                let valid = String.concat ", " allowed
                Error $"Unknown argument '{k}' for {tool}. Valid: {valid}."
            | None -> props |> Array.filter (fun (_, v) -> match v with JsonValue.Null -> false | _ -> true) |> Array.toList |> Ok
        | Ok _ -> Error "The arguments must be a JSON object."

    let private tryArg (name: string) (args: Args) = args |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

    /// The received value as JSON text (long strings cut), so the error shows what the client sent.
    let private describeValue (v: JsonValue) =
        match v with
        | JsonValue.String s ->
            let t = if s.Length > 40 then s.Substring(0, 40) + "..." else s
            "\"" + t.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""
        | JsonValue.Boolean b -> if b then "true" else "false"
        | JsonValue.Integer i -> string i
        | JsonValue.Float f -> string f
        | JsonValue.Array _ -> "a list"
        | JsonValue.Record _ -> "an object"
        | _ -> "null"

    let private wrongType (name: string) (expected: string) (got: JsonValue) =
        Error $"Argument '{name}' must be {expected} (got {describeValue got})."

    /// A string (a number is taken as its text, so `tier: 1` works); blank is absent.
    let private optString (name: string) (args: Args) : Result<string option, string> =
        match tryArg name args with
        | None -> Ok None
        | Some (JsonValue.String s) -> Ok (if s.Trim() = "" then None else Some (s.Trim()))
        | Some (JsonValue.Integer i) -> Ok (Some (string i))
        | Some v -> wrongType name "a string" v

    let private reqString (name: string) (args: Args) : Result<string, string> =
        match optString name args with
        | Ok (Some s) -> Ok s
        | Ok None -> Error $"Argument '{name}' is required."
        | Error e -> Error e

    /// One value or a list of them.
    let private optStrings (name: string) (args: Args) : Result<string list, string> =
        match tryArg name args with
        | None -> Ok []
        | Some (JsonValue.String s) -> Ok (if s.Trim() = "" then [] else [ s.Trim() ])
        | Some (JsonValue.Integer i) -> Ok [ string i ]
        | Some (JsonValue.Array items) ->
            let texts =
                items
                |> Array.toList
                |> List.map (fun v ->
                    match v with
                    | JsonValue.String s -> Some (s.Trim())
                    | JsonValue.Integer i -> Some (string i)
                    | _ -> None)
            if texts |> List.exists Option.isNone then wrongType name "a string or a list of strings" (JsonValue.Array items)
            else Ok (texts |> List.choose id |> List.filter (fun s -> s <> ""))
        | Some v -> wrongType name "a string" v

    let private optBool (name: string) (args: Args) : Result<bool option, string> =
        match tryArg name args with
        | None -> Ok None
        | Some (JsonValue.Boolean b) -> Ok (Some b)
        | Some (JsonValue.String s) when s.Trim().ToLowerInvariant() = "true" -> Ok (Some true)
        | Some (JsonValue.String s) when s.Trim().ToLowerInvariant() = "false" -> Ok (Some false)
        | Some v -> wrongType name "true or false" v

    let private optInt (name: string) (args: Args) : Result<int option, string> =
        match tryArg name args with
        | None -> Ok None
        | Some (JsonValue.Integer i) -> Ok (Some (int i))
        | Some (JsonValue.Float f) when f = System.Math.Floor f -> Ok (Some (int f))
        | Some (JsonValue.String s) when s <> "" && s |> Seq.forall System.Char.IsDigit -> Ok (Some (int s))
        | Some v -> wrongType name "a whole number" v

    /// `entity`, which must be one of `valid`.
    let private optEntity (valid: Resolve.Noun list) (args: Args) : Result<Resolve.Noun option, string> =
        match optString "entity" args with
        | Error e -> Error e
        | Ok None -> Ok None
        | Ok (Some s) ->
            match Resolve.Noun.tryParse s with
            | Some n when List.contains n valid -> Ok (Some n)
            | _ ->
                let names = valid |> List.map Resolve.Noun.name |> String.concat ", "
                Error $"Invalid entity '{s}'. Valid: {names}."

    /// `sort`, one of the sort keys; `descending` alone is refused, as the CLI refuses `--asc` and `--desc` without `--sort`.
    let private optSort (args: Args) : Result<Query.SortKey option, string> =
        match optString "sort" args with
        | Error e -> Error e
        | Ok None ->
            if (tryArg "descending" args).IsSome then Error "Argument 'descending' needs 'sort'." else Ok None
        | Ok (Some s) ->
            match Query.SortKey.parse s with
            | Ok k -> Ok (Some k)
            | Error _ ->
                let names = String.concat ", " Query.SortKey.names
                Error $"Invalid sort '{s}'. Valid: {names}."

    // ------------------------------------------------------------------------------------------ resolving

    let private label (r: Resolve.Ref) = $"{r.Kind}: {r.Qualified}"

    let private exact (input: string) (r: Resolve.Ref) =
        lower input = lower r.Name || lower input = lower r.Qualified || lower input = lower r.Id

    let private fail (text: string) = { Text = text; IsError = true }

    /// The most candidates an ambiguity lists.
    [<Literal>]
    let private MaxCandidates = 12

    let private ambiguityText (input: string) (refs: Resolve.Ref list) =
        let shown = refs |> List.truncate MaxCandidates
        let hidden = refs.Length - shown.Length
        [ $"Ambiguous: '{input}' matches {refs.Length}. Repeat with name and entity set to one of:" ]
        @ (shown |> List.map (fun r -> "  " + label r))
        @ (if hidden > 0 then [ $"  ... {hidden} more; use a longer name or set entity" ] else [])
        |> String.concat "\n"

    let private missingText (kinds: string) (m: Resolve.Missing) =
        let elsewhere =
            m.Elsewhere |> List.map (fun r -> $"There is {r.Kind} '{r.Name}': repeat with entity={r.Kind}.")
        let didYouMean =
            if m.Suggestions.IsEmpty then [] else "Did you mean:" :: (m.Suggestions |> List.map (fun r -> "  " + label r))
        ($"No {kinds} '{m.Input}'." :: elsewhere) @ didYouMean |> String.concat "\n"

    /// What `name` is: the one thing it names (with the `Resolved` line when it was not an exact match), or the error
    /// answer with the candidates.
    let private resolveName (nouns: Resolve.Noun list) (entity: Resolve.Noun option) (index: Index.Index) (name: string)
        : Result<Resolve.Ref * string list, ToolResult> =
        let resolution =
            match entity with
            | Some n -> Resolve.resolve index n name
            | None -> Resolve.resolveAmong nouns index name
        let kinds =
            match entity with
            | Some n -> Resolve.Noun.name n
            | None -> nouns |> List.map Resolve.Noun.name |> String.concat ", " |> fun s -> $"{s} named"
        match resolution with
        | Resolve.Found r ->
            let note = if exact name r then [] else [ $"Resolved '{name.Trim()}' to {r.Kind} {r.Qualified}" ]
            Ok (r, note)
        | Resolve.Ambiguous refs -> Error (fail (ambiguityText (name.Trim()) refs))
        | Resolve.NotFound m -> Error (fail (missingText (if entity.IsSome then kinds else "match for") m))

    let private allNouns = Resolve.Noun.all

    let private lines (parts: string list list) = parts |> List.concat |> String.concat "\n"

    // ------------------------------------------------------------------------------------------ find

    let private plural (n: int) (one: string) (many: string) = if n = 1 then $"{n} {one}" else $"{n} {many}"

    /// The filter arguments by the name `Query.filtersOf` uses (`kind` is the app kind), and what each is called here.
    let private filterNames = [ "system", "system"; "owner", "owner"; "repo", "repo"; "lifecycle", "lifecycle"; "tier", "tier"; "kind", "appKind"; "tech", "tech"; "app", "app"; "tag", "tag"; "unused", "unused"; "no-uses", "noUses"; "edges", "edges" ]

    let private argNameOf (f: string) = filterNames |> List.find (fun (k, _) -> k = f) |> snd

    /// What `app` is, for an agent that read it as an app name.
    let private appHint =
        "Note: app filters types by the app they are in (entity=type); it is not an app name filter. "
        + "To find an app by name put the name in terms (find terms=<name> entity=app); to list the apps of a system use system=<System>."

    let private filtersOf (args: Args) : Result<Query.Filters, string> =
        result {
            let! systems = optStrings "system" args
            let! owners = optStrings "owner" args
            let! repos = optStrings "repo" args
            let! lifecycles = optStrings "lifecycle" args
            let! tiers = optStrings "tier" args
            let! kinds = optStrings "appKind" args
            let! techs = optStrings "tech" args
            let! apps = optStrings "app" args
            let! tags = optStrings "tag" args
            let! unused = optBool "unused" args
            let! noUses = optBool "noUses" args
            let! edges = optBool "edges" args
            return
                { Query.Filters.empty with
                    Systems = systems; Owners = owners; Repos = repos; Lifecycles = lifecycles; Tiers = tiers; Kinds = kinds
                    Techs = techs; Apps = apps; Tags = tags
                    Unused = defaultArg unused false; NoUses = defaultArg noUses false; Edges = defaultArg edges false }
        }

    let private runFind (rank: string list -> string list option) (index: Index.Index) (args: Args) : Result<ToolResult, string> =
        result {
            let! terms = optString "terms" args
            let! entity = optEntity allNouns args
            let! filters = filtersOf args
            let! limit = optInt "limit" args
            let! sort = optSort args
            let! descending = optBool "descending" args
            // `*` and blanks mean no terms: the call lists instead of searching
            let words =
                (defaultArg terms "").Split([| ' '; '\t'; '\n' |])
                |> Array.toList
                |> List.filter (fun w -> w <> "" && w.Trim('*') <> "")
            let listing = words.IsEmpty
            let ranking = if listing then None else rank words
            let limit = max 1 (defaultArg limit (if listing then 100 else 20))
            let entity = if listing && entity.IsNone then Query.listingNoun filters else entity
            if listing && entity.IsNone then
                return
                    if (Query.Filters.set filters).IsEmpty then
                        fail "find needs terms, or a kind or filter to list. Valid: find entity=app (or system, owner, repo); find appKind=Service; find system=<System>; find terms=<words>."
                    else
                        let names = Query.Filters.set filters |> List.map argNameOf |> String.concat ", "
                        fail ($"No kind takes all of these filters together: {names}. " + (if filters.Apps.IsEmpty then "Drop one, or set entity." else appHint))
            else
            match entity with
            | None ->
                let options = { Query.FindOptions.defaults with Filters = filters; Ranking = ranking; Limit = limit; Sort = sort; Descending = descending }
                match Query.find index words options with
                | Error e -> return fail e
                | Ok f ->
                    let shown = f.Systems.Rows.Length + f.Apps.Rows.Length + f.Owners.Rows.Length + f.Repos.Rows.Length + f.Types.Rows.Length
                    let total = f.Systems.Total + f.Apps.Total + f.Owners.Total + f.Repos.Total + f.Types.Total
                    let scope = f.TypesScope.Replace("--app ", "app=").Replace("--system ", "system=").Trim()
                    let more =
                        if f.TypesMore = 0 then []
                        elif scope = "" then [ $"... {f.TypesMore} more types: narrow with find entity=type and app=<System/App> or system=<System>" ]
                        else [ $"... {f.TypesMore} more types: find with entity=type and {scope}" ]
                    let body = QueryText.Compact.find { f with TypesMore = 0 }
                    let text =
                        if shown = 0 then lines [ [ body ]; (if filters.Apps.IsEmpty then [] else [ appHint ]) ]
                        else lines [ [ body ]; more; [ $"{shown} shown of {total}" ] ]
                    return { Text = text; IsError = false }
            | Some noun ->
                let has = Query.filtersOf noun
                let bad =
                    Query.Filters.set filters |> List.tryFind (fun f -> not (List.contains f has))
                match bad with
                | Some f ->
                    let argName = argNameOf f
                    let valid = has |> List.map (fun k -> filterNames |> List.find (fun (n, _) -> n = k) |> snd) |> String.concat ", "
                    return fail ($"entity={Resolve.Noun.name noun} does not take '{argName}'. Its filters: {valid}." + (if f = "app" then " " + appHint else ""))
                | None ->
                    let keys = Query.sortKeysOf noun
                    if sort.IsSome && not (List.contains sort.Value keys) then
                        let valid = keys |> List.map Query.SortKey.name |> String.concat ", "
                        return fail $"entity={Resolve.Noun.name noun} does not take sort={Query.SortKey.name sort.Value}. Its sort keys: {valid}."
                    elif noun = Resolve.Noun.Type && filters.Apps.IsEmpty && filters.Systems.IsEmpty then
                        return fail "entity=type needs the app or system argument: there are too many types to list at once."
                    else
                        let options : Query.ListOptions =
                            { Filters = filters; Terms = words; Ranking = ranking; Limit = Some limit; Offset = 0; Sort = sort; Descending = descending }
                        match Query.ls index noun options with
                        | Error e -> return fail e
                        | Ok page ->
                            // the paging hint of the CLI does not apply: the count line below says what is left
                            let body = QueryText.Compact.ls { page with Total = page.Offset + page.Rows.Length }
                            let hidden = page.Total - page.Rows.Length
                            let more =
                                if hidden > 0 then [ $"... {hidden} more not shown: raise limit or narrow with a filter" ] else []
                            let text =
                                if page.Rows.IsEmpty then body
                                else lines [ [ body ]; more; [ $"{page.Rows.Length} shown of {page.Total}" ] ]
                            return { Text = text; IsError = false }
        }

    // ------------------------------------------------------------------------------------------ show

    let private runShow (index: Index.Index) (args: Args) : Result<ToolResult, string> =
        result {
            let! name = reqString "name" args
            let! entity = optEntity allNouns args
            let! full = optBool "full" args
            match resolveName allNouns entity index name with
            | Error answer -> return answer
            | Ok (r, note) ->
                match Query.show index r with
                | None -> return fail $"{r.Qualified} is not in the index"
                | Some s -> return { Text = lines [ note; [ QueryText.Compact.show (defaultArg full false) s ] ]; IsError = false }
        }

    // ------------------------------------------------------------------------------------------ relations

    let private childCount (r: Query.Relation) = r.Branches |> List.sumBy (fun b -> b.Children.Length)

    let rec private descendants (bs: Index.Branch list) : int = bs |> List.sumBy (fun b -> b.Children.Length + descendants b.Children)

    /// `Complete at depth N: k direct, none more`: the direct neighbours and what lies beyond them. A rolled up system,
    /// owner or repo has one level. Not said when the tree was cut at the line cap (its own line says so).
    let private completeness (index: Index.Index) (way: Index.Way) (r: Resolve.Ref) (options: Query.RelationOptions) (rel: Query.Relation) =
        let rolled = r.Kind = "owner" || r.Kind = "repo" || r.Kind = "system"
        if rolled then $"Complete at depth 1: {rel.Rollups.Length} direct, none more"
        else
            let direct = rel.Branches.Length
            if rel.Depth = Index.AllDepth then
                let beyond = descendants rel.Branches
                $"Complete at depth all: {direct} direct, " + (if beyond = 0 then "none more" else $"{beyond} further")
            elif rel.Depth >= 2 then
                let beyond = descendants rel.Branches
                let where = if rel.Depth = 2 then "at depth 2" else $"at depths 2 to {rel.Depth}"
                $"Complete at depth {rel.Depth}: {direct} direct, " + (if beyond = 0 then "none more" else $"{beyond} {where}")
            else
                let deeper =
                    Query.relation index way r { options with Depth = 2 }
                    |> Option.map childCount
                    |> Option.defaultValue 0
                $"Complete at depth 1: {direct} direct, " + (if deeper = 0 then "none more" else $"{deeper} more at depth 2")

    let private runRelations (index: Index.Index) (args: Args) : Result<ToolResult, string> =
        result {
            let! name = reqString "name" args
            let! entity = optEntity allNouns args
            let! direction = optString "direction" args
            let! edgeNames = optStrings "edges" args
            let! expand = optBool "expand" args
            let! ways =
                match direction |> Option.map lower with
                | None | Some "both" -> Ok [ Index.Out; Index.In ]
                | Some "uses" -> Ok [ Index.Out ]
                | Some "used-by" -> Ok [ Index.In ]
                | Some other -> Error $"Invalid direction '{other}'. Valid: uses, used-by, both."
            let! depthValue =
                match tryArg "depth" args with
                | None -> Ok 1
                | Some (JsonValue.String s) when lower s = "all" -> Ok Index.AllDepth
                | Some v ->
                    match optInt "depth" args with
                    | Ok (Some d) when d >= 1 -> Ok d
                    | Ok (Some d) -> Error (Query.depthError (string d))
                    | Ok None -> Ok 1
                    | Error _ -> Error (Query.depthError (describeValue v))
            let validKinds = "contains, references, inherits, uses, collaborates"
            let! edges =
                edgeNames
                |> List.collect (fun e -> e.Split(',') |> Array.toList)
                |> List.map (fun e ->
                    match Index.LinkKind.tryParse e with
                    | Some k -> Ok k
                    | None -> Error $"Unknown edge kind '{e.Trim()}'. Valid: {validKinds}.")
                |> List.fold (fun acc x ->
                    match acc, x with
                    | Error e, _ -> Error e
                    | _, Error e -> Error e
                    | Ok xs, Ok k -> Ok (xs @ [ k ])) (Ok [])
            let options : Query.RelationOptions = { Depth = depthValue; Edges = edges; Expand = defaultArg expand false }
            match resolveName allNouns entity index name with
            | Error answer -> return answer
            | Ok (r, note) ->
                let sections =
                    ways
                    |> List.map (fun way -> way, Query.relation index way r options)
                if sections |> List.exists (fun (_, rel) -> rel.IsNone) then return fail $"{r.Qualified} is not in the index"
                else
                    let sections = sections |> List.map (fun (way, rel) -> way, rel.Value)
                    let narrow (text: string) =
                        text.Replace("Narrow with --edges <kinds> or --depth 1.", "Narrow with edges or depth=1.")
                    let render (way: Index.Way) (rel: Query.Relation) =
                        let all = (narrow (QueryText.Compact.relation rel)).Split('\n') |> Array.toList
                        let capped = all |> List.exists (fun l -> l.Contains " more lines. Narrow with")
                        let tail = if capped then [] else [ completeness index way r options rel ]
                        all.Head, all.Tail @ tail
                    let rendered = sections |> List.map (fun (way, rel) -> way, render way rel)
                    let root = rendered.Head |> snd |> fst
                    let body =
                        match rendered with
                        | [ (_, (_, rest)) ] -> rest
                        | many ->
                            many
                            |> List.collect (fun (way, (_, rest)) -> (if way = Index.Out then "uses:" else "used by:") :: rest)
                    return { Text = lines [ note; [ root ]; body ]; IsError = false }
        }

    // ------------------------------------------------------------------------------------------ impact

    let private countsText (i: Index.Impact) =
        let apps = plural i.Affected.Length "app" "apps"
        let teams = plural i.Teams.Length "team" "teams"
        let users = plural i.Users.Length "user" "users"
        if i.Users.IsEmpty then $"{apps}, {teams}" else $"{apps}, {teams}, {users}"

    let private runImpact (index: Index.Index) (args: Args) : Result<ToolResult, string> =
        result {
            let kinds = [ Resolve.Noun.App; Resolve.Noun.System ]
            let! name = reqString "name" args
            let! entity = optEntity kinds args
            let! throughEvents = optBool "throughEvents" args
            let events = defaultArg throughEvents false
            match resolveName kinds entity index name with
            | Error answer -> return answer
            | Ok (r, note) ->
                match Query.impact index events r, Query.impact index (not events) r with
                | Some chosen, Some other ->
                    let line =
                        let same = chosen.Affected.Length = other.Affected.Length && chosen.Teams.Length = other.Teams.Length && chosen.Users.Length = other.Users.Length
                        let chosenName, otherName = if events then "with events", "dependency reading" else "dependency reading", "with events"
                        let otherText = if same then "same" else countsText other
                        $"Complete: {countsText chosen} ({chosenName}; {otherName}: {otherText})"
                    return { Text = lines [ note; [ QueryText.Compact.impact chosen; line ] ]; IsError = false }
                | _ -> return fail $"Nothing to analyse for {r.Qualified}: it has no apps in the index"
        }

    // ------------------------------------------------------------------------------------------ run

    let private argNames (tool: string) =
        match tool with
        | "find" -> [ "terms"; "entity"; "system"; "owner"; "repo"; "lifecycle"; "tier"; "appKind"; "tech"; "app"; "tag"; "unused"; "noUses"; "edges"; "sort"; "descending"; "limit" ]
        | "show" -> [ "name"; "entity"; "full" ]
        | "relations" -> [ "name"; "entity"; "direction"; "depth"; "edges"; "expand" ]
        | _ -> [ "name"; "entity"; "throughEvents" ]

    /// Answers a `tools/call`: the tool `toolName` with `argsJson` (the arguments object as JSON text; blank is none) over
    /// `index`. `rank` ranks entity ids for search terms (`IndexStore.ranking`), None: `Query` scores them itself. Never
    /// throws on bad input: it answers with `IsError = true`.
    let runWith (rank: string list -> string list option) (index: Index.Index) (toolName: string) (argsJson: string) : ToolResult =
        if not (tools |> List.exists (fun t -> t.Name = toolName)) then
            let names = tools |> List.map (_.Name) |> String.concat ", "
            fail $"Unknown tool '{toolName}'. Tools: {names}."
        else
            match parseArgs (argNames toolName) toolName argsJson with
            | Error e -> fail e
            | Ok args ->
                let outcome =
                    match toolName with
                    | "find" -> runFind rank index args
                    | "show" -> runShow index args
                    | "relations" -> runRelations index args
                    | _ -> runImpact index args
                match outcome with
                | Ok answer -> answer
                | Error e -> fail e

    /// `runWith` with no search engine ranking.
    let run (index: Index.Index) (toolName: string) (argsJson: string) : ToolResult =
        runWith (fun _ -> None) index toolName argsJson
