namespace Haya.Core

open Haya.Core.SiteModel

/// A capability's flow as an inline svg (ADR042): collaborators and classes in columns left to right, calls as curves with an
/// arrow. Plain strings, no scripts; colours come from the site's css (`.flow-*`), so it follows light and dark. Every name goes
/// through `SiteFrame.esc`. Positions are whole numbers worked out from the nodes only, so both stacks write the same bytes.
module SiteSvg =

    let private nodeWidth = 200
    let private nodeHeight = 46
    let private columnGap = 160
    let private rowGap = 18
    let private margin = 12
    let private maxChars = 28

    let private clipTo (n: int) (text: string) = if text.Length <= n then text else text.Substring(0, n - 1) + "…"

    let private clip = clipTo maxChars

    let private esc = SiteFrame.esc

    /// The svg of a flow, for the page at `path` (a node that names a page links to it). "" when there is nothing to draw.
    let flow (path: string) (f: CapabilityFlow) : string =
        if f.Nodes.IsEmpty then ""
        else
            let crossesApps = (f.Nodes |> List.map (_.App) |> List.filter (fun a -> a <> "") |> List.distinct).Length > 1
            let columns = f.Nodes |> List.map (_.Column) |> List.distinct |> List.sort
            let rowsIn (c: int) = f.Nodes |> List.filter (fun n -> n.Column = c)
            let tallest = columns |> List.map (fun c -> (rowsIn c).Length) |> List.max
            let columnHeight (n: int) = n * nodeHeight + (n - 1) * rowGap
            let height = columnHeight tallest + 2 * margin
            let width = columns.Length * nodeWidth + (columns.Length - 1) * columnGap + 2 * margin
            let columnIndex (c: int) = columns |> List.findIndex ((=) c)
            // each column is centred against the tallest
            let position =
                f.Nodes
                |> List.collect (fun n ->
                    let rows = rowsIn n.Column
                    let row = rows |> List.findIndex (fun r -> r.Id = n.Id)
                    let x = margin + columnIndex n.Column * (nodeWidth + columnGap)
                    let y = margin + (columnHeight tallest - columnHeight rows.Length) / 2 + row * (nodeHeight + rowGap)
                    [ n.Id, (x, y) ])
                |> Map.ofList
            let node (n: FlowNode) =
                let x, y = position.[n.Id]
                // a class's file is in its tooltip, whole; a collaborator's technology or system is its second line, and when the flow
                // crosses apps a class says which app it is in
                let shown =
                    if n.Kind = "caller" || n.Kind = "callee" then n.Detail
                    elif crossesApps then n.App
                    else ""
                let body =
                    "<rect class=\"flow-node flow-" + n.Kind + "\" x=\"" + string x + "\" y=\"" + string y + "\" width=\"" + string nodeWidth
                    + "\" height=\"" + string nodeHeight + "\" rx=\"6\"/>"
                    + "<text class=\"flow-name\" x=\"" + string (x + 10) + "\" y=\"" + string (y + (if shown = "" then 28 else 19)) + "\">" + esc (clip n.Name) + "</text>"
                    + (if shown = "" then ""
                       else "<text class=\"flow-detail\" x=\"" + string (x + 10) + "\" y=\"" + string (y + 36) + "\">" + esc (clip shown) + "</text>")
                let title = "<title>" + esc n.Name + (if n.Detail = "" then "" else " (" + esc n.Detail + ")") + "</title>"
                if n.Path = "" then "<g>" + title + body + "</g>"
                else "<a href=\"" + esc (SiteFrame.prefixOf path + n.Path) + "\"><g>" + title + body + "</g></a>"
            let edgePoints (e: FlowEdge) =
                match Map.tryFind e.From position, Map.tryFind e.To position with
                | Some (fx, fy), Some (tx, ty) ->
                    let x1, y1 = fx + nodeWidth, fy + nodeHeight / 2
                    let x2, y2 = tx, ty + nodeHeight / 2
                    Some (x1, y1, x2, y2)
                | _ -> None
            let curve (e: FlowEdge) =
                match edgePoints e with
                | Some (x1, y1, x2, y2) ->
                    let mid = (x1 + x2) / 2
                    "<path class=\"flow-edge" + (if e.Event then " flow-event" else "") + "\" d=\"M" + string x1 + " " + string y1
                    + " C" + string mid + " " + string y1 + " " + string mid + " " + string y2 + " " + string x2 + " " + string y2
                    + "\" marker-end=\"url(#flow-arrow)\"/>"
                | None -> ""
            // labels are drawn last, so no node covers one
            let label (e: FlowEdge) =
                match edgePoints e with
                | Some (x1, y1, x2, y2) when e.Label <> "" ->
                    "<text class=\"flow-label\" x=\"" + string ((x1 + x2) / 2) + "\" y=\"" + string ((y1 + y2) / 2 - 4) + "\" text-anchor=\"middle\">"
                    + esc (clipTo 24 e.Label) + "</text>"
                | _ -> ""
            "<svg class=\"flow\" xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 " + string width + " " + string height + "\" width=\"" + string width
            + "\" height=\"" + string height + "\" role=\"img\" aria-label=\"" + esc ("How " + f.App.Name + " is called and what it calls") + "\">"
            + "<defs><marker id=\"flow-arrow\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto\">"
            + "<path class=\"flow-head\" d=\"M0 0 L10 5 L0 10 z\"/></marker></defs>\n"
            + (f.Edges |> List.map curve |> String.concat "\n") + "\n"
            + (f.Nodes |> List.map node |> String.concat "\n") + "\n"
            + (f.Edges |> List.map label |> List.filter (fun l -> l <> "") |> String.concat "\n")
            + "</svg>"
