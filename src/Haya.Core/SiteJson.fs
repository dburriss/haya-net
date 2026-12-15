namespace Haya.Core

open Flexi.Json
open Haya.Core.SiteModel

/// A site page as json (ADR033), the data behind the html and the answer to `Accept: application/json`. Every document has
/// `version`, `kind` and `path` (relative to the site root); empty strings and lists are left out. Paths are route paths such as
/// `owners/billing/index.html`. Free of reflection so it compiles under Fable.
module SiteJson =

    /// Version of the page documents and of `assets/search.json`.
    [<Literal>]
    let Version = "0.1"

    let private str = Index.Json.str
    let private int = Index.Json.int
    let private record = Index.Json.record
    let private array = Index.Json.array

    let private opt (name: string) (value: string) = if value = "" then [] else [ name, str value ]
    let private optList (name: string) (xs: string list) = if xs.IsEmpty then [] else [ name, Index.Json.strings xs ]
    let private optItems (name: string) (f: 'a -> JsonValue) (xs: 'a list) = if xs.IsEmpty then [] else [ name, array f xs ]

    let private refJson (r: Ref) = record [ yield "name", str r.Name; yield! opt "url" r.Path ]

    /// Optional (ADR038): the raw sums and maxima of an app's or system's code; the averages are derived from them.
    let private optTotals (t: Analysis.CodeTotals option) = match t with Some x -> [ "metrics", Encode.codeTotals x ] | None -> []

    let private appJson (a: AppInfo) =
        record
            [ yield "name", str a.Name
              yield "url", str a.Path
              yield! opt "description" a.Summary
              yield! opt "system" a.System
              yield! opt "systemUrl" a.SystemPath
              yield! opt "owner" a.Owner
              yield! opt "ownerUrl" a.OwnerPath
              yield! opt "tech" a.Tech
              yield! opt "kind" a.Kind
              yield! opt "tier" a.Tier
              yield! opt "lifecycle" a.Lifecycle
              yield! opt "repository" a.Repository
              yield! optList "tags" a.Tags
              yield! optTotals a.Totals ]

    let private connectionJson (c: Connection) =
        record
            [ yield "name", str c.Name
              yield "kind", str c.Kind
              yield! opt "system" c.System
              yield! opt "label" c.Label
              if c.Count > 0 then yield "count", int c.Count
              yield! opt "url" c.Path ]

    let private componentJson (c: ComponentRef) = record [ yield "name", str c.Name; yield! opt "source" c.Source; yield! opt "url" c.Url ]

    let private responsibilityJson (r: ResponsibilityRow) =
        record [ yield "description", str r.Description; yield "components", array componentJson r.Components ]

    let private collaboratorJson (c: CollaboratorRow) =
        record
            [ yield "name", str c.Name
              yield! opt "url" c.Path
              yield! opt "tech" c.Tech
              yield! opt "description" c.Description
              yield "components", array componentJson c.Components ]

    let private capabilityAppJson (a: CapabilityApp) = record [ yield "name", str a.Name; yield! opt "url" a.Path; yield! opt "system" a.System ]

    let private capabilityJson (c: CapabilityRow) =
        record [ yield "id", str c.Id; yield "name", str c.Text; yield "url", str c.Path; yield "apps", array capabilityAppJson c.Apps; yield! optItems "components" componentJson c.Components ]

    let private flowNodeJson (n: FlowNode) =
        record [ yield "id", str n.Id; yield "column", int n.Column; yield "kind", str n.Kind; yield "name", str n.Name; yield! opt "detail" n.Detail; yield! opt "app" n.App; yield! opt "system" n.System; yield "entity", str n.Entity; yield! opt "url" n.Path ]

    let private flowEdgeJson (e: FlowEdge) =
        record
            [ yield "from", str e.From
              yield "to", str e.To
              yield! opt "label" e.Label
              if e.Event then yield "event", JsonValue.Boolean true
              if not e.Responsibilities.IsEmpty then yield "responsibilities", array str e.Responsibilities ]

    /// A flow as json; the capability page embeds it for the script that draws it.
    let flowJson (f: CapabilityFlow) =
        record
            [ yield "app", capabilityAppJson f.App
              yield "callGraph", JsonValue.Boolean f.CallGraph
              yield "nodes", array flowNodeJson f.Nodes
              yield "edges", array flowEdgeJson f.Edges ]

    let private classMetricsJson (r: ClassMetricsRow) =
        record (
            [ yield "name", str r.Class.Name
              yield! opt "source" r.Class.Source
              yield! opt "url" r.Class.Url
              yield "explorer", str r.ExplorerLink
              yield "metrics", Encode.codeMetrics r.Metrics ])

    let private header (kind: string) (page: Page) = [ "version", str Version; "kind", str kind; "path", str (pathOf page) ]

    /// The document of a page. The explorer's is a pointer to its html.
    let page (p: Page) : JsonValue =
        match p with
        | Overview c ->
            record (
                header "overview" p
                @ [ "owners", int c.Owners; "systems", int c.Systems; "apps", int c.Apps; "types", int c.Types; "capabilities", int c.Capabilities ]
                @ optTotals c.Code
                @ (match c.Unplaced with Some u -> [ "unplaced", Encode.codeTotals u ] | None -> []))
        | OwnerList rows ->
            record (
                header "owners" p
                @ [ "owners",
                    rows
                    |> array (fun r ->
                        record
                            [ yield "name", str r.Name
                              yield "url", str r.Path
                              yield "apps", int r.Apps
                              yield "types", int r.Types
                              yield! optItems "systems" refJson r.Systems ]) ])
        | OwnerDetail o ->
            record (
                header "owner" p
                @ [ "name", str o.Name; "types", int o.Types ]
                @ optItems "systems" refJson o.Systems
                @ [ "apps", array appJson o.Apps ])
        | SystemList (rows, unplaced) ->
            record (
                header "systems" p
                @ (match unplaced with Some u -> [ "unplaced", Encode.codeTotals u ] | None -> [])
                @ [ "systems",
                    rows
                    |> array (fun r ->
                        record
                            [ yield "name", str r.Name
                              yield "url", str r.Path
                              yield! opt "description" r.Summary
                              yield "apps", int r.Apps
                              yield! optItems "owners" refJson r.Owners
                              yield! optTotals r.Totals ]) ])
        | SystemDetail s ->
            record (
                header "system" p
                @ [ "name", str s.Name ]
                @ opt "description" s.Summary
                @ opt "owner" s.Owner
                @ opt "ownerUrl" s.OwnerPath
                @ [ "types", int s.Types; "apps", array appJson s.Apps ]
                @ optItems "owners" refJson s.Owners
                @ optItems "uses" connectionJson s.Uses
                @ optItems "usedBy" connectionJson s.UsedBy
                @ optTotals s.Totals)
        | AppDetail a ->
            record (
                header "app" p
                @ [ "app", appJson a.App; "types", int a.Types ]
                @ optItems "responsibilities" responsibilityJson a.Responsibilities
                @ optItems "collaborators" collaboratorJson a.Collaborators
                @ optItems "uses" connectionJson a.Uses
                @ optItems "usedBy" connectionJson a.UsedBy
                @ [ "explorer", str a.ExplorerLink ]
                @ optTotals a.Totals
                @ optItems "classes" classMetricsJson a.Classes)
        | Capabilities rows -> record (header "capabilities" p @ [ "capabilities", array capabilityJson rows ])
        | CapabilityDetail c ->
            record (header "capability" p @ [ "capability", capabilityJson c.Row; "flows", array flowJson c.Flows; yield! optItems "noteworthy" componentJson c.Noteworthy ])
        | Explorer -> record (header "explorer" p @ [ "html", str ExplorerPath ])

    /// `assets/search.json`: every owner, system, app and capability with what the search box matches on.
    let search (routes: Route list) : JsonValue =
        let item (kind: string) (name: string) (description: string) (tags: string list) (tech: string) (url: string) =
            record [ yield "kind", str kind; yield "name", str name; yield! opt "description" description; yield! optList "tags" tags; yield! opt "tech" tech; yield "url", str url ]
        let items =
            routes
            |> List.choose (fun r ->
                match r.Page with
                | OwnerDetail o -> Some (item "owner" o.Name "" [] "" o.Path)
                | SystemDetail s -> Some (item "system" s.Name s.Summary [] "" s.Path)
                | AppDetail a -> Some (item "app" a.App.Name a.App.Summary a.App.Tags a.App.Tech a.App.Path)
                | _ -> None)
        let capabilities =
            routes
            |> List.collect (fun r ->
                match r.Page with
                | Capabilities rows -> rows |> List.map (fun c -> item "capability" c.Text "" [] "" c.Path)
                | _ -> [])
        record [ "version", str Version; "items", items @ capabilities |> List.toArray |> JsonValue.Array ]
