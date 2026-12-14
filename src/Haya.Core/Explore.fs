namespace Haya.Core

open Haya.Core.Analysis

/// The interactive html graph explorer: one self-contained page with the viewer inlined and the graph embedded as JSON.
module Explore =

    let private titleToken = "@@HAYA_TITLE@@"
    let private dataToken = "@@HAYA_DATA@@"

    let escapeHtml (s: string) =
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;")

    /// The page for a graph. The title goes into the head (before the data) and the data is not scanned for tokens, so
    /// neither can inject into the other.
    let render (viewer: ViewerSettings) (title: string) (graph: Graph.Graph) =
        let json = graph |> Encode.graphWith viewer |> Serializer.toScriptSafeJson
        let template = ViewerAssets.template
        let at = template.IndexOf dataToken
        let before = template.Substring(0, at).Replace(titleToken, escapeHtml title)
        let after = template.Substring(at + dataToken.Length)
        before + json + after

    /// The graph with each own system's metrics set to the totals the index gives it (ADR038: its types, each counted once,
    /// so a pooled type several apps reach is not counted per app). With no type graphs the graph is as built: the plain sum
    /// of the totals of the apps.
    let withSystemTotals (typeGraphs: Index.TypeGraph list) (apps: App list) (graph: Graph.Graph) : Graph.Graph =
        if typeGraphs.IsEmpty then graph
        else
            let index = Index.ofGraph (Graph.ofApps Detail.Members apps) typeGraphs
            let totalsOf (n: Graph.Node) =
                match Map.tryFind ("sys:" + n.Id) index.ById with
                | Some e -> e.Totals
                | None -> n.Metrics
            { graph with
                Nodes =
                    graph.Nodes
                    |> List.map (fun n ->
                        if n.Kind = Graph.NodeKind.System && n.OwnSystem then { n with Metrics = totalsOf n } else n) }

    /// The page for the apps, with the system totals of the type graphs (see `withSystemTotals`).
    /// The title is short on purpose: the systems are in the graph itself.
    /// The classes are on the page from `Detail.Components`; their constructors, members and dependencies at `Detail.Members`.
    let sprintHtmlWith (viewer: ViewerSettings) (detail: Detail) (typeGraphs: Index.TypeGraph list) (apps: App list) =
        render viewer "Haya Explorer" (Graph.ofApps detail apps |> withSystemTotals typeGraphs apps)

    /// The page for the apps, without type graphs: a system's metrics are the sum of its apps'.
    let sprintHtml (viewer: ViewerSettings) (detail: Detail) (apps: App list) = sprintHtmlWith viewer detail [] apps
