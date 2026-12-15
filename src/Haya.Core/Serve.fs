namespace Haya.Core

open Haya.Core.SiteModel

/// The request handler behind `site serve`: pure and Fable-safe, so the .NET tool and the Bun CLI answer identically. A shell
/// builds a `Snapshot` (`prepare`), then maps each HTTP request to `respond` and writes the `Response`. Nothing here touches
/// a filesystem: only the known routes and the four assets are ever served.
module Serve =

    type Options = { Cors: bool }

    /// The site as served: its routes, every page rendered up front as html and json, and the assets.
    type Snapshot =
        { Routes: Route list
          /// `(route, html, json)` per route.
          Pages: (Route * string * string) list
          /// Asset path (`assets/style.css`) to content.
          Assets: Map<string, string> }

    /// Status, headers (in a stable order) and body. Content-Length is deliberately not set: the shells set it from the body
    /// they write (and for HEAD from the GET body), which avoids computing a UTF-8 length here.
    type Response = { Status: int; Headers: (string * string) list; Body: string }

    /// A snapshot from an explorer page (as `Site.files` takes it) and the index.
    let ofIndex (explorer: string) (index: Index.Index) : Snapshot =
        let rs = Site.routes index
        let files = Site.files explorer index |> Map.ofList
        let pageOf (r: Route) ext =
            let path = r.Path.Substring(0, r.Path.Length - "index.html".Length) + ext
            Map.tryFind path files |> Option.defaultValue ""
        { Routes = rs
          Pages = rs |> List.map (fun r -> r, pageOf r "index.html", pageOf r "index.json")
          Assets = files |> Map.filter (fun p _ -> p.StartsWith "assets/") }

    /// A snapshot of a persisted index, built like `Site.filesOfPersisted` (same explorer, same files).
    let prepare (viewer: ViewerSettings) (persisted: Index.Persisted) (index: Index.Index) : Result<Snapshot, string> =
        Index.apps persisted
        |> Result.map (fun apps ->
            let snapshot = ofIndex (Explore.sprintHtml viewer (Site.detailOfPersisted persisted apps) apps) index
            { snapshot with Assets = Site.catalogFiles apps |> List.fold (fun m (p, c) -> Map.add p c m) snapshot.Assets })

    let private assetTypes =
        [ "assets/style.css", "text/css; charset=utf-8"
          "assets/app.js", "text/javascript; charset=utf-8"
          "assets/search.json", "application/json; charset=utf-8"
          "assets/search.js", "text/javascript; charset=utf-8"
          BackstageCatalogPath, "application/yaml; charset=utf-8"
          DatadogCatalogPath, "application/yaml; charset=utf-8"
          LikeC4ModelPath, "text/plain; charset=utf-8" ]

    let private cors (options: Options) (headers: (string * string) list) =
        if options.Cors then headers @ [ "Access-Control-Allow-Origin", "*" ] else headers

    let private text (options: Options) status (extra: (string * string) list) (body: string) =
        { Status = status
          Headers = cors options ([ "Content-Type", "text/plain; charset=utf-8" ] @ extra)
          Body = body }

    let private assetPath (path: string) =
        let noFragment = match path.IndexOf '#' with -1 -> path | i -> path.Substring(0, i)
        let noQuery = match noFragment.IndexOf '?' with -1 -> noFragment | i -> noFragment.Substring(0, i)
        noQuery.TrimStart('/')

    let private get (options: Options) (snapshot: Snapshot) (path: string) (accept: string) : Response =
        let asset = assetPath path
        if asset.StartsWith "assets/" || asset.StartsWith "catalog/" then
            match Map.tryFind asset snapshot.Assets, List.tryFind (fun (p, _) -> p = asset) assetTypes with
            | Some body, Some (_, contentType) -> { Status = 200; Headers = cors options [ "Content-Type", contentType ]; Body = body }
            | _ -> text options 404 [] "Not found\n"
        else
            let vary = [ "Vary", "Accept" ]
            match Site.negotiate snapshot.Routes path accept with
            | Site.Found (page, format) ->
                match snapshot.Pages |> List.tryFind (fun (r, _, _) -> r.Page = page) with
                | Some (_, html, json) ->
                    let contentType, body =
                        match format with
                        | Site.Html -> "text/html; charset=utf-8", html
                        | Site.Json -> "application/json; charset=utf-8", json
                    { Status = 200; Headers = cors options ([ "Content-Type", contentType ] @ vary); Body = body }
                | None -> text options 404 vary "Not found\n"
            | Site.NotFound -> text options 404 vary "Not found\n"
            | Site.NotAcceptable -> text options 406 vary "Not acceptable: available as text/html and application/json\n"

    /// The response to a request. `httpMethod` is case-insensitive; `path` is the request target (leading `/` and a query string
    /// are fine); `accept` is the `Accept` header ("" when absent). GET and HEAD only (HEAD is GET with an empty body); OPTIONS
    /// is a CORS preflight when `options.Cors`, otherwise 405 like any other method.
    let respond (options: Options) (snapshot: Snapshot) (httpMethod: string) (path: string) (accept: string) : Response =
        match httpMethod.ToUpperInvariant() with
        | "GET" -> get options snapshot path accept
        | "HEAD" -> { get options snapshot path accept with Body = "" }
        | "OPTIONS" when options.Cors ->
            { Status = 204
              Headers =
                [ "Access-Control-Allow-Origin", "*"
                  "Access-Control-Allow-Methods", "GET, HEAD, OPTIONS"
                  "Access-Control-Allow-Headers", "Accept"
                  "Access-Control-Max-Age", "600" ]
              Body = "" }
        | _ ->
            let allow = if options.Cors then "GET, HEAD, OPTIONS" else "GET, HEAD"
            text options 405 [ "Allow", allow ] "Method not allowed\n"
