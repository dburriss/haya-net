namespace Haya.Core

/// The page shell of the site (ADR033): head, nav bar, breadcrumbs and the relative prefix that makes every link work from
/// `file://` at any depth. Knows nothing about the pages' content, so a shared library could take it later.
module SiteFrame =

    let esc (s: string) = Explore.escapeHtml s

    /// `../` for each directory a path is below the site root: "" for `index.html`, `../../` for `apps/a/b/index.html`.
    let prefixOf (path: string) : string =
        path.Split('/') |> Array.skip 1 |> Array.map (fun _ -> "../") |> String.concat ""

    /// A link from the page at `path` to the route `target`.
    let link (path: string) (target: string) (text: string) : string =
        "<a href=\"" + esc (prefixOf path + target) + "\">" + esc text + "</a>"

    /// A link, or just the text when there is no page.
    let linkOrText (path: string) (target: string) (text: string) : string =
        if target = "" then esc text else link path target text

    let private navItems =
        [ "", "Overview", SiteModel.OverviewPath
          "owners", "Owners", SiteModel.OwnersPath
          "systems", "Systems", SiteModel.SystemsPath
          "capabilities", "Capabilities", SiteModel.CapabilitiesPath
          "explorer", "Explorer", SiteModel.ExplorerPath ]

    /// The nav section a path belongs to; apps are under systems.
    let private sectionOf (path: string) =
        match path.Split('/') with
        | [| _ |] -> ""
        | parts when parts[0] = "apps" -> "systems"
        | parts -> parts[0]

    /// The nav bar at `path`: brand, the five sections (the current one marked) and the slot the search script fills.
    let nav (path: string) =
        let section = sectionOf path
        let items =
            navItems
            |> List.map (fun (key, text, target) ->
                let current = if key = section then " aria-current=\"page\"" else ""
                "<a class=\"item\" href=\"" + esc (prefixOf path + target) + "\"" + current + ">" + esc text + "</a>")
            |> String.concat ""
        "<nav class=\"nav\"><span class=\"brand\">Haya</span>" + items + "<div class=\"search\" id=\"site-search\"></div></nav>"

    /// Breadcrumbs: each `(name, route)`; a route of "" is the current page.
    let private crumbs (path: string) (trail: (string * string) list) =
        if trail.IsEmpty then ""
        else
            let parts =
                trail
                |> List.map (fun (name, target) -> if target = "" then "<span>" + esc name + "</span>" else link path target name)
                |> String.concat ""
            "<div class=\"crumbs\">" + parts + "</div>"

    /// The whole page at `path`: `title` in the head, `trail` as breadcrumbs, `body` in the main area.
    let page (path: string) (title: string) (trail: (string * string) list) (body: string) : string =
        let root = prefixOf path
        String.concat
            "\n"
            [ "<!doctype html>"
              "<html lang=\"en\">"
              "<head>"
              "<meta charset=\"utf-8\">"
              "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
              "<title>" + esc title + "</title>"
              "<link rel=\"stylesheet\" href=\"" + root + "assets/style.css\">"
              "<link rel=\"alternate\" type=\"application/json\" href=\"index.json\">"
              "</head>"
              "<body data-root=\"" + root + "\">"
              nav path
              "<main>"
              crumbs path trail
              body
              "<p class=\"foot\"><a href=\"index.json\">This page as JSON</a></p>"
              "</main>"
              "<script src=\"" + root + "assets/search.js\"></script>"
              "<script src=\"" + root + "assets/app.js\"></script>"
              "</body>"
              "</html>"
              "" ]
