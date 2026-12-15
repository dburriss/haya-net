namespace Haya.Core

/// The site's look and its small script (ADR033), as strings written to `assets/style.css` and `assets/app.js`. Plain on purpose;
/// light and dark follow the browser. The script only adds: a search box over the search index, and sort and filter on tables.
/// Every page is navigable without it.
module SiteTheme =

    /// The nav bar's own styles: scoped under `.nav` (its variables too), so the explorer page, which has its own global styles
    /// and no `assets/style.css` (its CSP blocks it), can inline just this. The other pages get it as part of `css`.
    let navCss =
        """.nav {
  --bg: #ffffff; --fg: #1f2328; --muted: #656d76; --line: #d0d7de; --accent: #0969da; --card: #f6f8fa; --head: #f0f3f6;
  font: 15px/1.5 system-ui, -apple-system, "Segoe UI", sans-serif; color: var(--fg); flex: none;
}
@media (prefers-color-scheme: dark) {
  .nav { --bg: #0d1117; --fg: #e6edf3; --muted: #8d96a0; --line: #30363d; --accent: #58a6ff; --card: #161b22; --head: #1c2128; }
}
/* the explorer has its own theme switch, which sets data-theme on the page */
:root[data-theme="dark"] .nav { --bg: #0d1117; --fg: #e6edf3; --muted: #8d96a0; --line: #30363d; --accent: #58a6ff; --card: #161b22; --head: #1c2128; }
:root[data-theme="light"] .nav { --bg: #ffffff; --fg: #1f2328; --muted: #656d76; --line: #d0d7de; --accent: #0969da; --card: #f6f8fa; --head: #f0f3f6; }
.nav { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 20px; padding: 10px 24px; border-bottom: 1px solid var(--line); background: var(--card); }
.nav .brand { font-weight: 700; color: var(--fg); }
.nav a { text-decoration: none; }
.nav a.item:hover { text-decoration: underline; }
.nav a.item { color: var(--fg); padding: 2px 0; border-bottom: 2px solid transparent; }
.nav a.item[aria-current="page"] { border-bottom-color: var(--accent); font-weight: 600; }
.nav .search { position: relative; margin-left: auto; }
.nav .search input { width: 240px; padding: 5px 9px; border: 1px solid var(--line); border-radius: 6px; background: var(--bg); color: var(--fg); }
.nav .results { position: absolute; right: 0; top: 34px; width: 360px; max-width: 90vw; margin: 0; padding: 4px 0; list-style: none; background: var(--bg); border: 1px solid var(--line); border-radius: 6px; box-shadow: 0 6px 18px rgba(0,0,0,.2); z-index: 10; }
.nav .results li a { display: block; padding: 5px 12px; color: var(--fg); }
.nav .results li a:hover, .nav .results li a:focus { background: var(--head); text-decoration: none; }
.nav .results .kind { color: var(--muted); font-size: 12px; margin-left: 6px; }
"""

    let css =
        """:root {
  --bg: #ffffff; --fg: #1f2328; --muted: #656d76; --line: #d0d7de; --accent: #0969da; --card: #f6f8fa; --head: #f0f3f6;
}
@media (prefers-color-scheme: dark) {
  :root { --bg: #0d1117; --fg: #e6edf3; --muted: #8d96a0; --line: #30363d; --accent: #58a6ff; --card: #161b22; --head: #1c2128; }
}
* { box-sizing: border-box; }
body { margin: 0; overflow-x: hidden; background: var(--bg); color: var(--fg); font: 15px/1.5 system-ui, -apple-system, "Segoe UI", sans-serif; }
a { color: var(--accent); text-decoration: none; }
a:hover { text-decoration: underline; }
"""
        + navCss
        + """main { max-width: 1100px; margin: 0 auto; padding: 20px 24px 60px; }
.crumbs { color: var(--muted); font-size: 13px; margin-bottom: 8px; }
.crumbs a + a::before, .crumbs span::before { content: "/"; margin: 0 6px; color: var(--muted); }
h1 { margin: 4px 0 8px; font-size: 26px; }
h2 { margin: 28px 0 8px; font-size: 18px; border-bottom: 1px solid var(--line); padding-bottom: 4px; }
h3 { margin: 0 0 6px; font-size: 15px; }
p.lead { color: var(--muted); margin: 0 0 12px; }
table { border-collapse: collapse; width: 100%; margin: 8px 0; }
th, td { text-align: left; padding: 6px 10px; border-bottom: 1px solid var(--line); vertical-align: top; }
th { background: var(--head); font-weight: 600; white-space: nowrap; }
tr:target td { background: var(--head); }
table.sortable th { cursor: pointer; }
table.sortable th[data-dir="asc"]::after { content: " \25B2"; font-size: 10px; }
table.sortable th[data-dir="desc"]::after { content: " \25BC"; font-size: 10px; }
.filter { display: block; margin: 8px 0 0; padding: 5px 9px; width: 260px; max-width: 100%; border: 1px solid var(--line); border-radius: 6px; background: var(--bg); color: var(--fg); }
.facts { display: grid; grid-template-columns: max-content 1fr; gap: 4px 16px; margin: 8px 0; }
.facts dt { color: var(--muted); }
.facts dd { margin: 0; }
.tag { display: inline-block; padding: 0 8px; margin: 0 4px 2px 0; border: 1px solid var(--line); border-radius: 10px; font-size: 12px; color: var(--muted); }
.cards { display: flex; flex-wrap: wrap; gap: 12px; margin: 12px 0; }
.card { flex: 1 1 160px; padding: 14px 16px; border: 1px solid var(--line); border-radius: 8px; background: var(--card); color: var(--fg); }
.card .n { font-size: 28px; font-weight: 700; display: block; }
ul.plain { margin: 4px 0; padding-left: 20px; }
.muted { color: var(--muted); }
td:last-child > a.open { display: inline-block; white-space: nowrap; padding: 1px 10px; border: 1px solid var(--line); border-radius: 6px; font-size: 13px; }
table td:has(> a.open) { text-align: right; }
.foot { margin-top: 32px; color: var(--muted); font-size: 12px; }
/* a flow (ADR044): a sequence of calls between systems, opened to apps and classes by a click; a wide one may use the whole window */
.flow-view { overflow-x: auto; margin: 8px calc(50% - 50vw); padding: 0 24px; }
svg.flow { max-width: none; font: 12px system-ui, -apple-system, "Segoe UI", sans-serif; }
svg.flow .flow-node { fill: var(--card); stroke: var(--line); stroke-width: 1.5; }
svg.flow .flow-system { fill: var(--head); }
svg.flow .flow-user { fill: var(--head); stroke-dasharray: 4 3; }
svg.flow .flow-class { fill: var(--bg); }
svg.flow .flow-carrier { stroke: var(--accent); stroke-width: 2; }
svg.flow .flow-bound { fill: var(--accent); fill-opacity: 0.06; stroke: var(--line); stroke-width: 1; }
svg.flow .flow-bound-label { fill: var(--muted); font-weight: 600; cursor: pointer; }
svg.flow .flow-name { fill: var(--fg); font-weight: 600; }
svg.flow .flow-detail, svg.flow .flow-label, svg.flow .flow-num { fill: var(--muted); }
svg.flow .flow-label { paint-order: stroke; stroke: var(--bg); stroke-width: 4px; }
svg.flow .flow-life { stroke: var(--line); stroke-dasharray: 3 4; }
svg.flow .flow-edge { fill: none; stroke: var(--muted); stroke-width: 1.5; }
svg.flow .flow-event { stroke-dasharray: 5 4; }
svg.flow .flow-head { fill: var(--muted); }
svg.flow .flow-hit { cursor: pointer; }
svg.flow .flow-hit:hover .flow-node, svg.flow .flow-hit:focus .flow-node { stroke: var(--accent); }
svg.flow .flow-hit:focus { outline: none; }
"""

    let private jsHead =
        """(function () {
  "use strict";
  var root = document.body.getAttribute("data-root") || "";

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined) e.textContent = text;
    return e;
  }
"""

    let private jsSearch =
        """  // ---- search: a box in the nav over assets/search.json (or window.HAYA_SEARCH, which also works from file://)
  var slot = document.getElementById("site-search");
  if (slot) {
    var input = el("input");
    input.type = "search";
    input.placeholder = "Search owners, systems, apps, capabilities";
    input.setAttribute("aria-label", "Search");
    var list = el("ul", "results");
    list.hidden = true;
    slot.appendChild(input);
    slot.appendChild(list);
    var items = null;
    var load = function (done) {
      if (items) return done();
      if (window.HAYA_SEARCH) { items = window.HAYA_SEARCH.items || []; return done(); }
      fetch(root + "assets/search.json").then(function (r) { return r.json(); })
        .then(function (d) { items = d.items || []; done(); })
        .catch(function () { items = []; done(); });
    };
    var text = function (i) {
      return [i.name, i.description || "", (i.tags || []).join(" "), i.tech || "", i.kind].join(" ").toLowerCase();
    };
    var show = function () {
      var terms = input.value.toLowerCase().split(/\s+/).filter(Boolean);
      list.textContent = "";
      if (!terms.length) { list.hidden = true; return; }
      var hits = items.filter(function (i) {
        var t = text(i);
        return terms.every(function (w) { return t.indexOf(w) >= 0; });
      }).slice(0, 10);
      hits.forEach(function (i) {
        var li = el("li");
        var a = el("a", "", i.name);
        a.href = root + i.url;
        a.appendChild(el("span", "kind", i.kind));
        li.appendChild(a);
        list.appendChild(li);
      });
      list.hidden = hits.length === 0;
    };
    input.addEventListener("input", function () { load(show); });
    document.addEventListener("click", function (e) { if (!slot.contains(e.target)) list.hidden = true; });
    input.addEventListener("keydown", function (e) {
      if (e.key === "Escape") { list.hidden = true; input.blur(); }
      if (e.key === "Enter") { var a = list.querySelector("a"); if (a) location.href = a.href; }
    });
  }
"""

    let private jsTables =
        """  // ---- tables: click a header to sort, a filter box above each table with more than one row, or always when it has data-filter="always"
  document.querySelectorAll("table.sortable").forEach(function (table) {
    var body = table.tBodies[0];
    if (!body) return;
    var rows = function () { return Array.prototype.slice.call(body.rows); };
    var cell = function (r, i) { return (r.cells[i] ? r.cells[i].textContent : "").trim(); };
    // a cell with a [data-sort] value sorts by it: numbers as numbers, and a cell with no value last, whichever the direction
    var key = function (r, i) {
      var c = r.cells[i], m = c && c.querySelector("[data-sort]");
      return m ? m.getAttribute("data-sort") : null;
    };
    table.querySelectorAll("th").forEach(function (th, i) {
      th.addEventListener("click", function () {
        var asc = th.getAttribute("data-dir") !== "asc";
        table.querySelectorAll("th").forEach(function (h) { h.removeAttribute("data-dir"); });
        th.setAttribute("data-dir", asc ? "asc" : "desc");
        rows().sort(function (a, b) {
          var kx = key(a, i), ky = key(b, i);
          if (kx !== null || ky !== null) {
            if (kx === "" || kx === null) return (ky === "" || ky === null) ? 0 : 1;
            if (ky === "" || ky === null) return -1;
            var d = Number(kx) - Number(ky);
            return asc ? d : -d;
          }
          var x = cell(a, i), y = cell(b, i);
          var c = x.localeCompare(y, undefined, { numeric: true, sensitivity: "base" });
          return asc ? c : -c;
        }).forEach(function (r) { body.appendChild(r); });
      });
    });
    if (rows().length > 1 || table.getAttribute("data-filter") === "always") {
      var f = el("input", "filter");
      f.type = "search";
      f.placeholder = "Filter";
      f.setAttribute("aria-label", "Filter the table");
      f.addEventListener("input", function () {
        var q = f.value.toLowerCase();
        rows().forEach(function (r) { r.hidden = q !== "" && r.textContent.toLowerCase().indexOf(q) < 0; });
      });
      // a link to a row (a search hit) must show that row: clear the filter, unhide it and scroll to it
      var reveal = function () {
        var id = decodeURIComponent(location.hash.slice(1));
        var r = id && rows().filter(function (x) { return x.id === id; })[0];
        if (!r) return;
        f.value = "";
        rows().forEach(function (x) { x.hidden = false; });
        r.scrollIntoView();
      };
      window.addEventListener("hashchange", reveal);
      reveal();
      table.parentNode.insertBefore(f, table);
    }
  });
})();
"""

    let private jsFlow =
        """  // ---- flow: a capability's calls as a sequence between systems, opened to apps and then classes by a click (ADR044)
  var SVGNS = "http://www.w3.org/2000/svg";
  function sv(tag, attrs, text) {
    var e = document.createElementNS(SVGNS, tag);
    for (var k in attrs) e.setAttribute(k, attrs[k]);
    if (text !== undefined) e.textContent = text;
    return e;
  }
  function clip(t, n) { return t.length <= n ? t : t.slice(0, n - 1) + "\u2026"; }
  function drawFlow(box, data) {
    var parts = {}, tops = [], leaf = {}, nodeOf = {}, opened = {};
    function part(id, label, kind, parent) {
      if (!parts[id]) {
        parts[id] = { id: id, label: label, kind: kind, parent: parent, kids: [], url: "", carrier: false };
        (parent ? parent.kids : tops).push(parts[id]);
      }
      return parts[id];
    }
    data.nodes.forEach(function (n) {
      var p, sys = n.system || "";
      nodeOf[n.id] = n;
      if (n.entity === "user") p = part("u:" + n.name, n.name, "user", null);
      else {
        var top = sys ? part("s:" + sys, sys, "system", null) : null;
        if (n.entity === "system") p = top || part("s:" + n.name, n.name, "system", null);
        else {
          p = part("a:" + sys + "/" + (n.entity === "class" ? n.app : n.name), n.entity === "class" ? n.app : n.name, "app", top);
          if (n.entity === "class") p = part("c:" + n.id, n.name, "class", p);
        }
      }
      if (n.url && !p.url) p.url = n.url;
      leaf[n.id] = p;
      if (n.kind === "carrier") for (var q = p; q; q = q.parent) q.carrier = true;
    });
    var own = {};
    data.nodes.forEach(function (n) { own[leaf[n.id].id] = true; });
    function expanded(p) { return opened[p.id] && p.kids.length > 0; }
    function chain(p) { var c = []; for (; p; p = p.parent) c.unshift(p); return c; }
    // the participant a node is drawn as: the first of its ancestors that is not opened
    function rep(p) { var c = chain(p), i = 0; while (i < c.length - 1 && opened[c[i].id]) i++; return c[i]; }
    var order = data.edges.map(function (e, i) { return { e: e, i: i }; });
    order.sort(function (a, b) {
      var d = nodeOf[a.e.from].column - nodeOf[b.e.from].column || nodeOf[a.e.to].column - nodeOf[b.e.to].column;
      return d || a.i - b.i;
    });
    var W = 160, HEAD = 44, GAP = 80, ROW = 46, STRIP = 22;
    function render() {
      var cols = [], bounds = [], at = {};
      function lay(p, depth) {
        if (!expanded(p)) { at[p.id] = cols.length; cols.push({ p: p }); return; }
        var from = cols.length;
        if (own[p.id]) { at[p.id] = cols.length; cols.push({ p: p, own: true }); }
        p.kids.forEach(function (k) { lay(k, depth + 1); });
        bounds.push({ p: p, depth: depth, from: from, to: cols.length - 1 });
      }
      tops.forEach(function (p) { lay(p, 0); });
      var maxDepth = bounds.reduce(function (m, b) { return Math.max(m, b.depth); }, -1);
      var y0 = bounds.length ? (maxDepth + 1) * STRIP + 6 : 8;
      var width = Math.max(1, cols.length) * (W + GAP) - GAP + 2 * (10 + 10 * (maxDepth + 1));
      var x0 = 10 + 10 * (maxDepth + 1);
      var top = y0 + HEAD, height = top + 28 + order.length * ROW + 20;
      var colX = function (i) { return x0 + i * (W + GAP); };
      var svg = sv("svg", { "class": "flow", xmlns: SVGNS, viewBox: "0 0 " + width + " " + height, width: width, height: height, role: "group",
        "aria-label": "How " + (box.getAttribute("data-app") || "the app") + " is called and what it calls" });
      var defs = sv("defs", {});
      var marker = sv("marker", { id: "flow-arrow", viewBox: "0 0 10 10", refX: 9, refY: 5, markerWidth: 7, markerHeight: 7, orient: "auto" });
      marker.appendChild(sv("path", { "class": "flow-head", d: "M0 0 L10 5 L0 10 z" }));
      defs.appendChild(marker);
      svg.appendChild(defs);
      bounds.sort(function (a, b) { return a.depth - b.depth; }).forEach(function (b) {
        var pad = 10 + 10 * (maxDepth - b.depth), x = colX(b.from) - pad, w = colX(b.to) + W + pad - x, y = b.depth * STRIP;
        svg.appendChild(sv("rect", { "class": "flow-bound", x: x, y: y, width: w, height: height - y - 4, rx: 8 }));
        var label = sv("text", { "class": "flow-bound-label", x: x + 8, y: y + 15, tabindex: 0, role: "button", "aria-expanded": "true" }, "\u2212 " + clip(b.p.label, 40));
        label.appendChild(sv("title", {}, "Collapse " + b.p.label));
        var collapse = function () { delete opened[b.p.id]; render(); };
        label.addEventListener("click", collapse);
        label.addEventListener("keydown", function (ev) { if (ev.key === "Enter" || ev.key === " ") { ev.preventDefault(); collapse(); } });
        svg.appendChild(label);
      });
      cols.forEach(function (c, i) {
        var x = colX(i), p = c.p, mid = x + W / 2;
        svg.appendChild(sv("line", { "class": "flow-life", x1: mid, y1: y0 + HEAD, x2: mid, y2: height - 12 }));
        var g = sv("g", { "class": "flow-hit" });
        var expandable = p.kids.length > 0 && !c.own;
        g.appendChild(sv("title", {}, p.label + (expandable ? " (click to open)" : "")));
        g.appendChild(sv("rect", { "class": "flow-node flow-" + p.kind + (p.carrier ? " flow-carrier" : ""), x: x, y: y0, width: W, height: HEAD, rx: 6 }));
        g.appendChild(sv("text", { "class": "flow-name", x: x + 10, y: y0 + 19 }, clip(p.label, 20)));
        g.appendChild(sv("text", { "class": "flow-detail", x: x + 10, y: y0 + 36 }, p.kind + (c.own ? " itself" : "")));
        if (expandable) g.appendChild(sv("text", { "class": "flow-name", x: x + W - 18, y: y0 + 19 }, "+"));
        if (expandable) {
          var open = function () { opened[p.id] = true; render(); };
          g.setAttribute("tabindex", "0"); g.setAttribute("role", "button");
          g.addEventListener("click", open);
          g.addEventListener("keydown", function (ev) { if (ev.key === "Enter" || ev.key === " ") { ev.preventDefault(); open(); } });
          svg.appendChild(g);
        } else if (p.url) {
          var a = sv("a", { href: root + p.url });
          a.appendChild(g);
          svg.appendChild(a);
        } else svg.appendChild(g);
      });
      order.forEach(function (o, k) {
        var e = o.e, a = at[rep(leaf[e.from]).id], b = at[rep(leaf[e.to]).id], y = top + 28 + k * ROW;
        var cls = "flow-edge" + (e.event ? " flow-event" : "");
        var label = (k + 1) + (e.label ? "  " + clip(e.label, 36) : "");
        if (a === b) {
          var cx = colX(a) + W / 2;
          svg.appendChild(sv("path", { "class": cls, d: "M" + cx + " " + (y - 8) + " h28 v16 h-28", "marker-end": "url(#flow-arrow)" }));
          svg.appendChild(sv("text", { "class": "flow-label", x: cx + 34, y: y + 4 }, label));
        } else {
          var x1 = colX(a) + W / 2, x2 = colX(b) + W / 2, dir = x2 > x1 ? 1 : -1;
          svg.appendChild(sv("path", { "class": cls, d: "M" + (x1 + 3 * dir) + " " + y + " H" + (x2 - 3 * dir), "marker-end": "url(#flow-arrow)" }));
          svg.appendChild(sv("text", { "class": "flow-label", x: (x1 + x2) / 2, y: y - 6, "text-anchor": "middle" }, label));
        }
      });
      while (box.firstChild) box.removeChild(box.firstChild);
      box.appendChild(svg);
    }
    render();
  }
  document.querySelectorAll(".flow-view").forEach(function (box) {
    var data = box.nextElementSibling;
    if (!data || data.className !== "flow-data") return;
    try { drawFlow(box, JSON.parse(data.textContent)); } catch (err) { /* the list of calls under it says the same */ }
  });
"""

    let js = jsHead + "\n" + jsSearch + "\n" + jsFlow + "\n" + jsTables

    /// The nav's search alone, for the explorer page (which cannot load `assets/app.js`): reads `data-root` from the body and
    /// the search index from `window.HAYA_SEARCH`, so the page inlines that before this.
    let navJs = jsHead + "\n" + jsSearch + "})();\n"
