namespace Haya.Core

/// The pure answer of an explore command (`<noun> ls | show | uses | used-by | impact`, `find`): resolve the name, run the
/// `Query` function, render in one of the formats and pick the exit code. Shared by the `haya` CLI (which parses its
/// flags into a `Request` and prints `Answer.Out` to stdout and `Answer.Err` to stderr). Pure over an `Index.Index` and
/// free of reflection and I/O, so it compiles under Fable.
///
/// Exit codes: 0 answered (including `find` with no results); 1 usage error (`Query` refused the filters, an unknown
/// entity); 2 a name did not resolve or was ambiguous (`show`, `uses`, `used-by`, `impact`). With the json format the
/// resolution object goes to `Out` and the code is still 2; in text and compact the message goes to `Err`.
module QueryAnswer =

    type Format =
        | Text
        | Compact
        | Json

    type Verb =
        | Ls of terms: string list * filters: Query.Filters * limit: int option * offset: int * sort: Query.SortKey option * descending: bool option
        | Find of terms: string list * filters: Query.Filters * sort: Query.SortKey option * descending: bool option
        | Show of name: string * full: bool
        | Relation of way: Index.Way * name: string * options: Query.RelationOptions
        | Impact of name: string * throughEvents: bool

    /// A parsed explore command. `Noun` is None for `find`.
    type Request =
        { Noun: Resolve.Noun option
          Verb: Verb
          /// `--format` as typed (auto | text | compact | json), None when absent.
          Format: string option
          Json: bool
          /// Show entity ids in the text format.
          Ids: bool }

    /// What a command came to: the exit code, the answer for stdout and the message for stderr ("" for none).
    type Answer = { Code: int; Out: string; Err: string }

    // ------------------------------------------------------------------------------------------ formats

    /// `--json` and `--format json` are JSON; `text` and `compact` are as asked; `auto` (the default) is compact when
    /// stdout is redirected (so a pipe or an agent gets the measured format) and text on a terminal.
    let formatOf (choice: string option) (json: bool) (redirected: bool) : Format =
        if json then Json
        else
            match choice |> Option.map (fun s -> s.ToLowerInvariant()) with
            | Some "json" -> Json
            | Some "text" -> Text
            | Some "compact" -> Compact
            | _ -> if redirected then Compact else Text

    // ------------------------------------------------------------------------------------------ answering

    let private ok (format: Format) (header: string) (body: string) : Answer =
        { Code = 0; Out = (if format = Compact then header + "\n" + body else body); Err = "" }

    let private failure (message: string) : Answer = { Code = 1; Out = ""; Err = "Error: " + message }

    /// The answer to `req` over `index`. `header` is the compact format's first line; `rank` ranks entity ids for search
    /// terms (None: `Query` scores them itself).
    let answer (index: Index.Index) (header: string) (rank: string list -> string list option) (format: Format) (req: Request) : Answer =
        let human : QueryText.Human.Options = { Ids = req.Ids }
        let nounOf () = req.Noun |> Option.defaultValue Resolve.Noun.App
        let withName (noun: Resolve.Noun) (name: string) (run: Resolve.Ref -> Answer) : Answer =
            match Resolve.resolve index noun name with
            | Resolve.Found r -> run r
            | resolution ->
                match format, QueryText.Json.resolution noun name resolution with
                | Json, Some json -> { Code = 2; Out = json; Err = "" }
                | _ -> { Code = 2; Out = ""; Err = QueryText.resolutionText noun name resolution }
        let rankOf (terms: string list) = if terms |> List.exists (fun t -> t.Trim() <> "") then rank terms else None
        match req.Verb with
        | Ls (terms, filters, limit, offset, sort, descending) ->
            let options : Query.ListOptions =
                { Filters = filters; Terms = terms; Ranking = rankOf terms; Limit = limit; Offset = offset; Sort = sort; Descending = descending }
            match Query.ls index (nounOf ()) options with
            | Error e -> failure e
            | Ok page ->
                ok format header
                    (match format with
                     | Text -> QueryText.Human.ls human page
                     | Compact -> QueryText.Compact.ls page
                     | Json -> QueryText.Json.ls page)
        | Find (terms, filters, sort, descending) when terms |> List.forall (fun t -> t.Trim() = "") ->
            // no terms: a filter lists, as the MCP find does (the first of apps, systems, owners, repos that has them all)
            match Query.listingNoun filters with
            | Some noun ->
                let options : Query.ListOptions =
                    { Query.ListOptions.empty with Filters = filters; Sort = sort; Descending = descending }
                match Query.ls index noun options with
                | Error e -> failure e
                | Ok page ->
                    ok format header
                        (match format with
                         | Text -> QueryText.Human.ls human page
                         | Compact -> QueryText.Compact.ls page
                         | Json -> QueryText.Json.ls page)
            | None ->
                let names = Query.Filters.set filters |> String.concat ", "
                failure (
                    if names = "" then
                        "find needs terms or a filter to list: haya find <terms>, or for example haya find --kind database."
                    else
                        $"No kind takes all of these filters together: {names}. Drop one, or use app ls, system ls, owner ls, repo ls or type ls.")
        | Find (terms, filters, sort, descending) ->
            let options = { Query.FindOptions.defaults with Filters = filters; Ranking = rankOf terms; Sort = sort; Descending = descending }
            match Query.find index terms options with
            | Error e -> failure e
            | Ok found ->
                ok format header
                    (match format with
                     | Text -> QueryText.Human.find human found
                     | Compact -> QueryText.Compact.find found
                     | Json -> QueryText.Json.find found)
        | Show (name, full) ->
            withName (nounOf ()) name (fun r ->
                match Query.show index r with
                | None -> failure $"{r.Name} is not in the index"
                | Some s ->
                    ok format header
                        (match format with
                         | Text -> QueryText.Human.show human s
                         | Compact -> QueryText.Compact.show full s
                         | Json -> QueryText.Json.show s))
        | Relation (way, name, options) ->
            withName (nounOf ()) name (fun r ->
                match Query.relation index way r options with
                | None -> failure $"{r.Name} is not in the index"
                | Some rel ->
                    ok format header
                        (match format with
                         | Text -> QueryText.Human.relation human rel
                         | Compact -> QueryText.Compact.relation rel
                         | Json -> QueryText.Json.relation rel))
        | Impact (name, throughEvents) ->
            withName (nounOf ()) name (fun r ->
                match Query.impact index throughEvents r with
                | None -> failure $"Nothing to analyse for {r.Name}: it has no apps in the index"
                | Some i ->
                    ok format header
                        (match format with
                         | Text -> QueryText.Human.impact human i
                         | Compact -> QueryText.Compact.impact i
                         | Json -> QueryText.Json.impact i))
