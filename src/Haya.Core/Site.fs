namespace Haya.Core

open Haya.Core.SiteModel

/// The static site (ADR033): its routes, its pages as html or json, every file `site generate` writes, and the one resolver
/// (`negotiate`) a server uses to turn a request path and `Accept` header into a page and a format.
module Site =

    type Format =
        | Html
        | Json

    type NegotiationResult =
        /// The page and the format to answer with.
        | Found of Page * Format
        | NotFound
        /// The `Accept` header allows neither html nor json (406).
        | NotAcceptable

    /// Every page of the index. The explorer is always the last.
    let routes (index: Index.Index) : Route list = SiteModel.build index

    /// A page as html or json. `explorer` is the html of the explorer page as written (`SiteHtml.explorerPage` of
    /// `Explore.sprintHtml` of the apps of the index); it is unused by every other page.
    let render (explorer: string) (format: Format) (page: Page) : string =
        match format with
        | Html -> SiteHtml.render explorer page
        | Json -> page |> SiteJson.page |> Serializer.toJson

    let private withJsonPath (path: string) = path.Substring(0, path.Length - "index.html".Length) + "index.json"

    /// Every file of the site as `(path, content)`: each route as `index.html` and `index.json` beside it, then
    /// `assets/style.css`, `assets/app.js`, `assets/search.json` and `assets/search.js` (the same index as a script, which a page
    /// opened from `file://` can read where `fetch` of the json cannot).
    let files (explorer: string) (index: Index.Index) : (string * string) list =
        let rs = routes index
        let searchJson = rs |> SiteJson.search |> Serializer.toJson
        let searchScript = "window.HAYA_SEARCH = " + (rs |> SiteJson.search |> Serializer.toScriptSafeJson) + ";\n"
        let explorerPage = SiteHtml.explorerPage searchScript explorer
        [ for r in rs do
            yield r.Path, render explorerPage Html r.Page
            yield withJsonPath r.Path, render explorerPage Json r.Page
          yield "assets/style.css", SiteTheme.css
          yield "assets/app.js", SiteTheme.js
          yield "assets/search.json", searchJson
          yield "assets/search.js", searchScript ]

    /// The Backstage and Datadog catalogs of the apps (as `haya backstage` and `haya datadog` write them, yaml) and the LikeC4
    /// model (as `haya likec4` writes one file), which the overview links for download. Empty when there are no apps.
    let catalogFiles (apps: Analysis.App list) : (string * string) list =
        if apps.IsEmpty then []
        else
            let likec4 =
                match LikeC4.generate { InputPaths = []; OutputPath = LikeC4ModelPath; Layout = SingleFile; System = None; CurrentDirectory = "" } apps with
                | Ok [ _, content ] -> [ LikeC4ModelPath, content ]
                | _ -> []
            [ BackstageCatalogPath,
              Backstage.generateCatalog { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" } apps
              DatadogCatalogPath,
              Datadog.generateCatalog { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" } apps ]
            @ likec4

    /// The detail the explorer is built at: always `Detail.Members` (classes, their constructors, members, dependencies and
    /// metrics), unless the cache holds nothing at that depth (it was built from describe files without members and with no
    /// type graphs), when it is `Detail.Components`.
    let detailOfPersisted (persisted: Index.Persisted) (apps: Analysis.App list) : Detail =
        let hasMembers =
            apps
            |> List.exists (fun a ->
                a.Components |> List.exists (fun c -> not c.Members.IsEmpty || not c.Constructors.IsEmpty || not c.Dependencies.IsEmpty || c.Metrics.IsSome))
        if not persisted.TypeGraphs.IsEmpty || hasMembers then Detail.Members else Detail.Components

    /// What to tell the user when the explorer could not be built at members detail; None at full detail.
    let fallbackNotice (persisted: Index.Persisted) : string option =
        match Index.apps persisted with
        | Ok apps when not apps.IsEmpty && detailOfPersisted persisted apps <> Detail.Members ->
            Some "The cache was built from describe files without members: the explorer shows the classes only, with no constructors, members, dependencies or code metrics per class. Describe with --detail members --metrics, or build the cache from the solution."
        | _ -> None

    /// Every file of the site of a persisted index: the explorer (at members detail, see `detailOfPersisted`) is built from the
    /// index's apps and the viewer settings, then `files`. Both CLIs call this so their output is the same.
    let filesOfPersisted (viewer: ViewerSettings) (persisted: Index.Persisted) (index: Index.Index) : Result<(string * string) list, string> =
        Index.apps persisted
        |> Result.map (fun apps ->
            files (Explore.sprintHtml viewer (detailOfPersisted persisted apps) apps) index @ catalogFiles apps)

    // ------------------------------------------------------------------------------------------ negotiation

    /// The route key of a path: its segments joined by `/`, with no `index.html` at the end ("" is the root).
    let private keyOfPath (path: string) =
        let parts = path.Split('/') |> Array.filter (fun p -> p <> "") |> Array.toList
        match List.rev parts with
        | "index.html" :: rest -> rest |> List.rev |> String.concat "/"
        | _ -> String.concat "/" parts

    /// The format an `Accept` header asks for: the highest `q` of the types we can make, the first listed on a tie. A missing
    /// header is html. None when nothing acceptable is listed.
    let private acceptedFormat (accept: string) : Format option =
        if System.String.IsNullOrWhiteSpace accept then Some Html
        else
            let quality (parameters: string list) =
                parameters
                |> List.tryPick (fun p ->
                    let p = p.Trim()
                    if p.StartsWith "q=" then
                        try Some (float (p.Substring 2)) with _ -> None
                    else None)
                |> Option.defaultValue 1.0
            accept.Split(',')
            |> Array.toList
            |> List.mapi (fun i entry ->
                let parts = entry.Split(';') |> Array.toList
                let mediaType = parts.Head.Trim().ToLowerInvariant()
                let format =
                    match mediaType with
                    | "application/json" | "application/*" -> Some Json
                    | "text/html" | "application/xhtml+xml" | "text/*" | "*/*" -> Some Html
                    | _ -> None
                let q = quality parts.Tail
                format |> Option.filter (fun _ -> q > 0.0) |> Option.map (fun f -> -q, i, f))
            |> List.choose id
            |> List.sortBy (fun (q, i, _) -> q, i)
            |> List.tryHead
            |> Option.map (fun (_, _, f) -> f)

    /// The page and format for a request. `path` may start with `/`, end in `/`, `index.html` or `index.json`, carry a `.json`
    /// suffix (`/owners/billing.json`) or a `?format=json` (or `html`) query; any of those chooses the format over `accept`. Otherwise
    /// `Accept` does: `application/json` is json, `text/html`, `*/*` or no header is html (a server answers with `Vary: Accept`).
    let negotiate (rs: Route list) (path: string) (accept: string) : NegotiationResult =
        let noFragment = match path.IndexOf '#' with -1 -> path | i -> path.Substring(0, i)
        let target, query =
            match noFragment.IndexOf '?' with
            | -1 -> noFragment, ""
            | i -> noFragment.Substring(0, i), noFragment.Substring(i + 1)
        let queryFormat =
            query.Split('&')
            |> Array.tryPick (fun kv ->
                match kv.ToLowerInvariant() with
                | "format=json" -> Some Json
                | "format=html" -> Some Html
                | _ -> None)
        let target, suffixFormat =
            if target.EndsWith "index.json" then target.Substring(0, target.Length - "index.json".Length), Some Json
            elif target.EndsWith ".json" then target.Substring(0, target.Length - ".json".Length), Some Json
            else target, None
        let key = keyOfPath target
        match rs |> List.tryFind (fun r -> keyOfPath r.Path = key) with
        | None -> NotFound
        | Some route ->
            match suffixFormat |> Option.orElse queryFormat with
            | Some f -> Found (route.Page, f)
            | None ->
                match acceptedFormat accept with
                | Some f -> Found (route.Page, f)
                | None -> NotAcceptable
