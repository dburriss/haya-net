namespace Haya.Core

open Haya.Core.SiteModel
open Haya.Core.SiteFrame

/// A site page as html (ADR033). Everything that comes from the analysed code goes through `Explore.escapeHtml`. Empty metadata
/// is left blank. The explorer page is the explorer's own html, passed in.
module SiteHtml =

    let private h1 (text: string) = "<h1>" + esc text + "</h1>"

    let private lead (text: string) = if text = "" then "" else "<p class=\"lead\">" + esc text + "</p>"

    let private cell (html: string) = "<td>" + html + "</td>"

    /// A table whose rows each have an id ("" for none), for a url fragment to point at.
    let private tableWithIds (attrs: string) (headers: string list) (rows: (string * string list) list) : string =
        let head = headers |> List.map (fun h -> "<th>" + esc h + "</th>") |> String.concat ""
        let tr (id: string) = if id = "" then "<tr>" else "<tr id=\"" + esc id + "\">"
        let body = rows |> List.map (fun (id, cells) -> tr id + (cells |> List.map cell |> String.concat "") + "</tr>") |> String.concat "\n"
        "<table class=\"sortable\"" + attrs + "><thead><tr>" + head + "</tr></thead>\n<tbody>\n" + body + "\n</tbody></table>"

    let private tableWith attrs headers (rows: string list list) = tableWithIds attrs headers (rows |> List.map (fun cells -> "", cells))

    let private table headers rows = tableWith "" headers rows

    let private tags (xs: string list) = xs |> List.map (fun t -> "<span class=\"tag\">" + esc t + "</span>") |> String.concat ""

    /// A definition list of the rows that have a value.
    let private facts (rows: (string * string) list) =
        let shown = rows |> List.filter (fun (_, v) -> v <> "")
        if shown.IsEmpty then ""
        else
            "<dl class=\"facts\">"
            + (shown |> List.map (fun (k, v) -> "<dt>" + esc k + "</dt><dd>" + v + "</dd>") |> String.concat "")
            + "</dl>"

    let private section (title: string) (html: string) = if html = "" then "" else "<h2>" + esc title + "</h2>\n" + html

    let private refs (path: string) (rs: Ref list) = rs |> List.map (fun r -> linkOrText path r.Path r.Name) |> String.concat ", "

    let private plural (n: int) (one: string) (many: string) = if n = 1 then one else many

    let private connections (path: string) (cs: Connection list) =
        if cs.IsEmpty then ""
        else
            let item (c: Connection) =
                let system = if c.System <> "" && c.Kind = "app" then " <span class=\"muted\">(" + esc c.System + ")</span>" else ""
                let note =
                    if c.Count > 0 then " <span class=\"muted\">" + string c.Count + plural c.Count " connection" " connections" + "</span>"
                    elif c.Label <> "" then " <span class=\"muted\">" + esc c.Label + "</span>"
                    else ""
                "<li>" + linkOrText path c.Path c.Name + system + " <span class=\"muted\">" + esc c.Kind + "</span>" + note + "</li>"
            "<ul class=\"plain\">" + (cs |> List.map item |> String.concat "") + "</ul>"

    /// A repository as a link when it is an http(s) address, otherwise as plain text.
    let private repoLink (repository: string) =
        let r = repository.Trim()
        if RepositorySettings.isUrl r && not (r |> Seq.exists System.Char.IsWhiteSpace) then
            "<a href=\"" + esc r + "\" target=\"_blank\" rel=\"noopener noreferrer\">" + esc r + "</a>"
        else esc repository

    // ---- the metric columns of an app or system list (ADR038): only when something listed was measured, so the table of a codebase
    // that was not measured is as it was. The sort key is the value times 100 as an integer, so it is the same on .NET and Bun.

    let private metricHeaders = [ "Cognitive/100"; "Worst method"; "Annotated" ]

    let private metricSpan (sortKey: string) (text: string) = "<span class=\"m\" data-sort=\"" + sortKey + "\">" + esc text + "</span>"

    let private hundredths (x: float) = string (int (System.Math.Floor (x * 100.0 + 0.5)))

    /// Three cells: cognitive complexity per 100 lines of code, the worst method's cognitive complexity, the annotated share of lines.
    let private metricCells (t: Analysis.CodeTotals option) : string list =
        match t with
        | None -> [ metricSpan "" "-"; metricSpan "" "-"; metricSpan "" "-" ]
        | Some totals ->
            let density = Analysis.Totals.densityCogC totals
            let share = Analysis.Totals.annotatedShareOfLloc totals
            [ metricSpan (match density with Some x -> hundredths x | None -> "") (QueryText.orDash density)
              metricSpan (string (totals.Total.MaxCogC * 100)) (string totals.Total.MaxCogC)
              metricSpan (match share with Some x -> hundredths (x * 100.0) | None -> "") (match share with Some x -> QueryText.percentOf x | None -> "-") ]

    /// The unplaced code as one sentence (ADR038); "" when there is none.
    let private unplacedSentence (t: Analysis.CodeTotals option) =
        match t with
        | Some u when u.Types > 0 ->
            "<p class=\"muted\">" + esc ("Unplaced: " + string u.Types + plural u.Types " type, " " types, " + string u.Total.Lloc + " lines of code, in shared projects that no app reaches.") + "</p>"
        | _ -> ""

    let private appsTable (path: string) (apps: AppInfo list) =
        if apps.IsEmpty then ""
        else
            let measured = apps |> List.exists (fun a -> a.Totals.IsSome)
            table
                ([ "Name"; "System"; "Tech"; "Kind"; "Tier"; "Lifecycle"; "Repository" ] @ (if measured then metricHeaders else []))
                [ for a in apps ->
                    [ link path a.Path a.Name
                      linkOrText path a.SystemPath a.System
                      esc a.Tech
                      esc a.Kind
                      esc a.Tier
                      esc a.Lifecycle
                      repoLink a.Repository ]
                    @ (if measured then metricCells a.Totals else []) ]

    // ------------------------------------------------------------------------------------------ pages

    let private overview (path: string) (c: Counts) =
        let code =
            match c.Code with
            | None -> ""
            | Some t ->
                let share = match Analysis.Totals.annotatedShareOfLloc t with Some x -> QueryText.percentOf x | None -> ""
                section
                    "Code"
                    (facts
                        [ "Types measured", string t.Types
                          "Lines of code", string t.Total.Lloc
                          "Annotated", (if share = "" then "" else share + " of lines of code") ])
        let card (target: string) (n: int) (label: string) =
            "<a class=\"card\" href=\"" + esc (prefixOf path + target) + "\"><span class=\"n\">" + string n + "</span>" + esc label + "</a>"
        h1 "Overview"
        + "<div class=\"cards\">"
        + card OwnersPath c.Owners (plural c.Owners "owner" "owners")
        + card SystemsPath c.Systems (plural c.Systems "system" "systems")
        + card SystemsPath c.Apps (plural c.Apps "app" "apps")
        + card CapabilitiesPath c.Capabilities (plural c.Capabilities "capability" "capabilities")
        + card ExplorerPath c.Types "components in the explorer"
        + "</div>"
        + code
        + unplacedSentence c.Unplaced
        + (if c.Apps = 0 then ""
           else
               let download (target: string) (label: string) =
                   "<li><a href=\"" + esc (prefixOf path + target) + "\" download>" + esc label + "</a></li>"
               section
                   "Catalogs"
                   ("<ul>"
                    + download BackstageCatalogPath "Backstage catalog (backstage.yaml)"
                    + download DatadogCatalogPath "Datadog catalog (datadog.yaml)"
                    + download LikeC4ModelPath "LikeC4 model (model.c4)"
                    + "</ul>"))

    let private ownerList (path: string) (rows: OwnerRow list) =
        h1 "Owners"
        + (if rows.IsEmpty then ""
           else
               table
                   [ "Owner"; "Apps"; "Components"; "Systems" ]
                   [ for r in rows -> [ link path r.Path r.Name; string r.Apps; string r.Types; refs path r.Systems ] ])

    let private ownerDetail (path: string) (o: OwnerDetail) =
        h1 o.Name
        + facts [ "Systems", refs path o.Systems; "Apps", string o.Apps.Length; "Components", string o.Types ]
        + section "Apps" (appsTable path o.Apps)

    let private systemList (path: string) (unplaced: Analysis.CodeTotals option) (rows: SystemRow list) =
        h1 "Systems"
        + unplacedSentence unplaced
        + (if rows.IsEmpty then ""
           else
               let measured = rows |> List.exists (fun r -> r.Totals.IsSome)
               table
                   ([ "System"; "Description"; "Apps"; "Owners" ] @ (if measured then metricHeaders else []))
                   [ for r in rows ->
                       [ link path r.Path r.Name; esc r.Summary; string r.Apps; refs path r.Owners ]
                       @ (if measured then metricCells r.Totals else []) ])

    /// The code metrics of an app or system as facts (ADR038); nothing when it was not measured.
    let private metricFacts (t: Analysis.CodeTotals option) =
        match t with
        | Some totals -> section "Code Metrics" (facts (QueryText.totalsRows totals |> List.map (fun (k, v) -> k, esc v)))
        | None -> ""

    /// The measured classes of an app as a table under its roll-up (ADR038); "" when none was measured.
    let private classMetrics (path: string) (classes: ClassMetricsRow list) =
        if classes.IsEmpty then ""
        else
            let num (n: int) = metricSpan (string (n * 100)) (string n)
            table
                [ "Class"; "Lines of code"; "Cyclomatic"; "Cognitive"; "Worst method"; "" ]
                [ for r in classes ->
                    let name = if r.Class.Url = "" then esc r.Class.Name else "<a href=\"" + esc r.Class.Url + "\">" + esc r.Class.Name + "</a>"
                    [ name + (if r.Class.Source = "" then "" else " <span class=\"muted\">" + esc r.Class.Source + "</span>")
                      num r.Metrics.Lloc; num r.Metrics.Cc; num r.Metrics.CogC
                      esc ("cc " + string r.Metrics.MaxCc + ", cognitive " + string r.Metrics.MaxCogC)
                      "<a class=\"open\" href=\"" + esc (prefixOf path + r.ExplorerLink) + "\" title=\"Open in the explorer\">Explorer</a>" ] ]

    let private systemDetail (path: string) (s: SystemDetail) =
        h1 s.Name
        + lead s.Summary
        + facts [ "Owner", (if s.Owner = "" then "" else linkOrText path s.OwnerPath s.Owner); "Owners of its apps", refs path s.Owners ]
        + section "Apps" (appsTable path s.Apps)
        + section "Uses" (connections path s.Uses)
        + section "Used by" (connections path s.UsedBy)
        + metricFacts s.Totals

    let private componentCells (cs: ComponentRef list) =
        cs
        |> List.map (fun c ->
            let name = if c.Url = "" then esc c.Name else "<a href=\"" + esc c.Url + "\">" + esc c.Name + "</a>"
            name + (if c.Source = "" then "" else " <span class=\"muted\">" + esc c.Source + "</span>"))
        |> String.concat "<br>"

    let private crc (path: string) (a: AppDetail) =
        let resps =
            if a.Responsibilities.IsEmpty then ""
            else table [ "Responsibility"; "Component" ] [ for r in a.Responsibilities -> [ linkOrText path r.Path r.Description; componentCells r.Components ] ]
        let collabs =
            if a.Collaborators.IsEmpty then ""
            else
                table
                    [ "Collaborator"; "Component"; "Tech"; "Description" ]
                    [ for c in a.Collaborators -> [ linkOrText path c.Path c.Name; componentCells c.Components; esc c.Tech; esc c.Description ] ]
        section "Responsibilities" resps + section "Collaborators" collabs

    let private appDetail (path: string) (a: AppDetail) =
        let app = a.App
        h1 app.Name
        + lead app.Summary
        + facts
            [ "System", (if app.System = "" then "" else linkOrText path app.SystemPath app.System)
              "Owner", (if app.Owner = "" then "" else linkOrText path app.OwnerPath app.Owner)
              "Tech", esc app.Tech
              "Kind", esc app.Kind
              "Tier", esc app.Tier
              "Lifecycle", esc app.Lifecycle
              "Repository", repoLink app.Repository
              "Tags", tags app.Tags
              "Explorer", link path a.ExplorerLink "Open in the explorer" ]
        + crc path a
        + section "Uses" (connections path a.Uses)
        + section "Used by" (connections path a.UsedBy)
        + metricFacts a.Totals
        + (if a.Totals.IsNone then section "Code Metrics" (classMetrics path a.Classes) else classMetrics path a.Classes)

    let private capabilities (path: string) (rows: CapabilityRow list) =
        // the System and Application cells list one line per app, in the same order, so the lines align
        let systems (c: CapabilityRow) = c.Apps |> List.map (fun a -> linkOrText path a.SystemPath a.System) |> String.concat "<br>"
        let apps (c: CapabilityRow) = c.Apps |> List.map (fun a -> linkOrText path a.Path a.Name) |> String.concat "<br>"
        h1 "Capabilities"
        + (if rows.IsEmpty then ""
           else
               tableWithIds
                   " data-filter=\"always\""
                   [ "Capability"; "System"; "Application" ]
                   [ for c in rows -> c.Id, [ link path c.Path c.Text; systems c; apps c ] ])

    /// The flow's diagram: a container and the flow as json, which `assets/app.js` draws as a sequence of calls between systems
    /// (opened to apps and classes by a click). Without the script the list of calls under it says the same.
    let private flowView (f: CapabilityFlow) =
        let json = SiteJson.flowJson f |> Serializer.toScriptSafeJson
        "<div class=\"flow-view\" data-app=\"" + esc f.App.Name + "\"></div><script type=\"application/json\" class=\"flow-data\">" + json + "</script>"

    /// The flow of one app: the diagram, and the same calls as a list (for a reader without the picture), or a note when nothing calls
    /// in or out. Without class dependencies (built without `members`) only the carriers' own collaborators can be shown.
    let private flowSection (path: string) (f: CapabilityFlow) =
        let name (id: string) = f.Nodes |> List.tryFind (fun n -> n.Id = id) |> Option.map (_.Name) |> Option.defaultValue id
        let calls =
            f.Edges
            |> List.map (fun e ->
                let text =
                    [ if e.Label <> "" then yield e.Label + (if e.Event then ", event" else "")
                      if not e.Responsibilities.IsEmpty then yield "for " + String.concat ", " e.Responsibilities ]
                let label = if text.IsEmpty then "" else " <span class=\"muted\">" + esc (String.concat "; " text) + "</span>"
                "<li>" + esc (name e.From) + " &rarr; " + esc (name e.To) + label + "</li>")
            |> String.concat ""
        let note =
            if f.CallGraph then ""
            else "<p class=\"muted\">Built without class dependencies, so only the collaborators of the classes that carry this capability are shown. Describe with <code>--detail members</code> to follow calls through the code.</p>"
        let called = f.Nodes |> List.exists (fun n -> n.Kind = "caller")
        let calling = f.Nodes |> List.exists (fun n -> n.Kind = "callee")
        let summary =
            match called, calling with
            | false, false -> "<p class=\"muted\">No incoming or outgoing calls are declared for this capability.</p>"
            | false, true -> "<p class=\"muted\">No incoming call is declared.</p>"
            | true, false -> "<p class=\"muted\">No outgoing call is declared.</p>"
            | true, true -> ""
        "<h3>" + linkOrText path f.App.Path f.App.Name + (if f.App.System = "" then "" else " <span class=\"muted\">(" + esc f.App.System + ")</span>") + "</h3>"
        + note
        + (if not (called || calling) then "" else flowView f)
        + summary
        + (if calls = "" then "" else "<ul class=\"plain\">" + calls + "</ul>")

    let private capabilityDetail (path: string) (c: CapabilityPage) =
        let row = c.Row
        let item (x: ComponentRef) =
            "<li>" + (if x.Url = "" then esc x.Name else "<a href=\"" + esc x.Url + "\" target=\"_blank\" rel=\"noopener noreferrer\">" + esc x.Name + "</a>") + (if x.Source = "" then "" else " <span class=\"muted\">" + esc x.Source + "</span>") + "</li>"
        let noteworthy = c.Noteworthy |> List.map item |> String.concat ""
        let components =
            row.Components
            |> List.map (fun x -> "<li>" + (if x.Url = "" then esc x.Name else "<a href=\"" + esc x.Url + "\" target=\"_blank\" rel=\"noopener noreferrer\">" + esc x.Name + "</a>") + (if x.Source = "" then "" else " <span class=\"muted\">" + esc x.Source + "</span>") + "</li>")
            |> String.concat ""
        h1 row.Text
        + facts
            [ "Provided by", row.Apps |> List.map (fun a -> linkOrText path a.Path a.Name + (if a.System = "" then "" else " <span class=\"muted\">(" + esc a.System + ")</span>")) |> String.concat ", " ]
        + section "Carried by" (if components = "" then "" else "<ul class=\"plain\">" + components + "</ul>")
        + section "Noteworthy" (if noteworthy = "" then "" else "<p class=\"muted\">Classes marked Important for this capability.</p><ul class=\"plain\">" + noteworthy + "</ul>")
        + section "Flow" (c.Flows |> List.map (flowSection path) |> String.concat "\n")

    /// The page's title and breadcrumbs (`(name, route)`, "" for the current page) and body.
    let private content (page: Page) : string * (string * string) list * string =
        let path = pathOf page
        match page with
        | Overview c -> "Overview", [], overview path c
        | OwnerList rows -> "Owners", [ "Overview", OverviewPath; "Owners", "" ], ownerList path rows
        | OwnerDetail o -> o.Name + " (owner)", [ "Overview", OverviewPath; "Owners", OwnersPath; o.Name, "" ], ownerDetail path o
        | SystemList (rows, unplaced) -> "Systems", [ "Overview", OverviewPath; "Systems", "" ], systemList path unplaced rows
        | SystemDetail s -> s.Name + " (system)", [ "Overview", OverviewPath; "Systems", SystemsPath; s.Name, "" ], systemDetail path s
        | AppDetail a ->
            let systemTrail = if a.App.System = "" then [] else [ a.App.System, a.App.SystemPath ]
            a.App.Name + " (app)",
            [ "Overview", OverviewPath; "Systems", SystemsPath ] @ systemTrail @ [ a.App.Name, "" ],
            appDetail path a
        | Capabilities rows -> "Capabilities", [ "Overview", OverviewPath; "Capabilities", "" ], capabilities path rows
        | CapabilityDetail c -> c.Row.Text, [ "Overview", OverviewPath; "Capabilities", CapabilitiesPath; c.Row.Text, "" ], capabilityDetail path c
        | Explorer -> "Explorer", [], ""

    /// The explorer page of the site: the viewer's own html with the site's nav above it (ADR033), so it navigates like every other
    /// page. The viewer's CSP (`default-src 'none'`) blocks `assets/*` and `fetch`, so the nav's styles, its search script and the
    /// search data (`searchData`, the `window.HAYA_SEARCH = ...;` script) are inlined. The viewer fills the height below the nav.
    /// Nothing is changed in the viewer itself, so `diagram -f html` is unchanged. Html without a `<body>` followed by `<div id="app"`
    /// is returned as it is.
    let explorerPage (searchData: string) (explorer: string) : string =
        let bodyAnchor = "<body>\n<div id=\"app\">"
        let at = explorer.IndexOf bodyAnchor
        let close = explorer.LastIndexOf "</body>"
        let head = explorer.IndexOf "</head>"
        if at < 0 || close < at || head < 0 || head > at then explorer
        else
            let layout =
                "<style>\n"
                + SiteTheme.navCss
                + "body { display: flex; flex-direction: column; }\n#app { flex: 1; height: auto; min-height: 0; }\n</style>\n"
            let appStart = at + "<body>\n".Length
            explorer.Substring(0, head)
            + layout
            + explorer.Substring(head, at - head)
            + "<body data-root=\"" + prefixOf ExplorerPath + "\">\n"
            + nav ExplorerPath
            + "\n"
            + explorer.Substring(appStart, close - appStart)
            + "<script>\n" + searchData + "</script>\n<script>\n" + SiteTheme.navJs + "</script>\n"
            + explorer.Substring close

    /// The html of a page. `explorer` is the html of the explorer page as it is to be written (`explorerPage`).
    let render (explorer: string) (page: Page) : string =
        match page with
        | Explorer -> explorer
        | _ ->
            let title, trail, body = content page
            SiteFrame.page (pathOf page) (title + " - Haya") trail body
