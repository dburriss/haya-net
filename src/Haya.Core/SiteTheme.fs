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
/* a flow (ADR044): the calls of a capability as a graph in a box of fixed height, systems opened to apps and classes by a click */
.flow-view { position: relative; height: 480px; margin: 8px 0; border: 1px solid var(--line); border-radius: 8px; background: var(--bg); overflow: hidden; }
.flow-view:fullscreen { height: 100vh; border: 0; border-radius: 0; }
.flow-tools { position: absolute; top: 8px; right: 8px; display: flex; gap: 4px; z-index: 1; }
.flow-tools button { font: 12px system-ui, sans-serif; color: var(--fg); background: var(--card); border: 1px solid var(--line); border-radius: 4px; padding: 2px 8px; cursor: pointer; }
.flow-tools button:hover { border-color: var(--accent); }
.flow-hint { position: absolute; left: 10px; bottom: 6px; font-size: 11px; color: var(--muted); }
svg.flow { display: block; width: 100%; height: 100%; cursor: grab; touch-action: none; user-select: none; font: 12px system-ui, -apple-system, "Segoe UI", sans-serif; }
svg.flow .flow-node { fill: var(--card); stroke: var(--line); stroke-width: 1.5; }
svg.flow .flow-system { fill: var(--head); }
svg.flow .flow-user { fill: var(--head); stroke-dasharray: 4 3; }
svg.flow .flow-class { fill: var(--bg); }
svg.flow .flow-carrier { stroke: var(--accent); stroke-width: 2; }
svg.flow .flow-bound { fill: var(--accent); fill-opacity: 0.06; stroke: var(--line); stroke-width: 1; }
svg.flow .flow-bound-label { fill: var(--muted); font-weight: 600; cursor: pointer; }
svg.flow .flow-name { fill: var(--fg); font-weight: 600; }
svg.flow .flow-detail, svg.flow .flow-label { fill: var(--muted); }
svg.flow .flow-label { paint-order: stroke; stroke: var(--bg); stroke-width: 5px; stroke-linejoin: round; }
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
        """  // ---- flow: a capability's calls as a graph in a box, systems opened to apps and then classes by a click (ADR044)
  var SVGNS = "http://www.w3.org/2000/svg";
  function sv(tag, attrs, text) {
    var e = document.createElementNS(SVGNS, tag);
    for (var k in attrs) e.setAttribute(k, attrs[k]);
    if (text !== undefined) e.textContent = text;
    return e;
  }
  function clip(t, n) { return t.length <= n ? t : t.slice(0, n - 1) + "\u2026"; }
  function drawFlow(box, data) {
    var parts = {}, tops = [], leaf = {}, opened = {}, own = {};
    function part(id, label, kind, parent) {
      if (!parts[id]) {
        parts[id] = { id: id, label: label, kind: kind, parent: parent, kids: [], url: "", carrier: false, col: 1e9, ownCol: 1e9 };
        (parent ? parent.kids : tops).push(parts[id]);
      }
      return parts[id];
    }
    data.nodes.forEach(function (n) {
      var p, sys = n.system || "";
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
      own[p.id] = true;
      p.ownCol = Math.min(p.ownCol, n.column);
      for (var q = p; q; q = q.parent) { q.col = Math.min(q.col, n.column); if (n.kind === "carrier") q.carrier = true; }
    });
    function expanded(p) { return opened[p.id] && p.kids.length > 0; }
    function chain(p) { var c = []; for (; p; p = p.parent) c.unshift(p); return c; }
    // the participant a node is drawn as: the first of its ancestors that is not opened
    function rep(p) { var c = chain(p), i = 0; while (i < c.length - 1 && opened[c[i].id]) i++; return c[i]; }
    var NW = 200, NH = 48, PAD = 22, HEADH = 30, GX = 190, GY = 28;

    // ---- layout: items in layers by the column of their nodes (callers first), layers left to right, each layer a centred stack
    function itemsOf(p) {
      var l = [];
      if (own[p.id]) l.push({ p: p, own: true, col: p.ownCol });
      p.kids.forEach(function (k) { l.push({ p: k, col: k.col }); });
      return l;
    }
    function arrange(list) {
      list.forEach(function (it) {
        if (it.own || !expanded(it.p)) { it.w = NW; it.h = NH; return; }
        var inner = arrange(itemsOf(it.p));
        it.w = inner.w + 2 * PAD; it.h = inner.h + HEADH + PAD;
        it.inner = inner.list;
      });
      var layers = {};
      list.forEach(function (it) { (layers[it.col] = layers[it.col] || []).push(it); });
      var keys = Object.keys(layers).map(Number).sort(function (a, b) { return a - b; }), x = 0, H = 0;
      var sizes = keys.map(function (k) {
        var w = 0, h = 0;
        layers[k].forEach(function (it) { w = Math.max(w, it.w); h += it.h; });
        h += GY * (layers[k].length - 1);
        H = Math.max(H, h);
        return { w: w, h: h };
      });
      keys.forEach(function (k, i) {
        var y = (H - sizes[i].h) / 2;
        layers[k].forEach(function (it) { it.x = x; it.y = y; y += it.h + GY; });
        x += sizes[i].w + GX;
      });
      return { w: Math.max(0, x - GX), h: H, list: list };
    }
    var bounds, boxes, whole;
    function place(list, ox, oy, depth) {
      list.forEach(function (it) {
        var x = ox + it.x, y = oy + it.y;
        if (it.inner) { bounds.push({ p: it.p, x: x, y: y, w: it.w, h: it.h, depth: depth }); place(it.inner, x + PAD, y + HEADH, depth + 1); }
        else boxes[it.p.id] = { p: it.p, own: !!it.own, x: x, y: y, w: it.w, h: it.h };
      });
    }
    var order = data.edges;

    // ---- the view: pan, zoom, fit
    var svg = sv("svg", { "class": "flow", xmlns: SVGNS, role: "group", "aria-label": "How " + (box.getAttribute("data-app") || "the app") + " is called and what it calls" });
    var defs = sv("defs", {}), marker = sv("marker", { id: "flow-arrow", viewBox: "0 0 10 10", refX: 9, refY: 5, markerWidth: 7, markerHeight: 7, orient: "auto" });
    marker.appendChild(sv("path", { "class": "flow-head", d: "M0 0 L10 5 L0 10 z" }));
    defs.appendChild(marker);
    svg.appendChild(defs);
    var world = sv("g", {});
    svg.appendChild(world);
    var v = { k: 1, x: 0, y: 0 }, moved = false;
    function apply() { world.setAttribute("transform", "translate(" + v.x + " " + v.y + ") scale(" + v.k + ")"); }
    function size() { return { w: box.clientWidth || 900, h: box.clientHeight || 480 }; }
    function fit() {
      var s = size(), k = Math.min(1.2, (s.w - 40) / Math.max(1, whole.w), (s.h - 40) / Math.max(1, whole.h));
      v.k = k; v.x = (s.w - whole.w * k) / 2; v.y = (s.h - whole.h * k) / 2; apply();
    }
    function zoom(f, cx, cy) {
      var s = size(), px = cx === undefined ? s.w / 2 : cx, py = cy === undefined ? s.h / 2 : cy, k = Math.max(0.2, Math.min(3, v.k * f));
      v.x = px - (px - v.x) * (k / v.k); v.y = py - (py - v.y) * (k / v.k); v.k = k; apply();
    }
    var drag = null;
    svg.addEventListener("pointerdown", function (ev) { drag = { x: ev.clientX, y: ev.clientY, vx: v.x, vy: v.y }; moved = false; });
    window.addEventListener("pointermove", function (ev) {
      if (!drag) return;
      var dx = ev.clientX - drag.x, dy = ev.clientY - drag.y;
      if (Math.abs(dx) + Math.abs(dy) > 4) moved = true;
      if (moved) { v.x = drag.vx + dx; v.y = drag.vy + dy; apply(); }
    });
    window.addEventListener("pointerup", function () { drag = null; });
    svg.addEventListener("wheel", function (ev) {
      if (!(ev.ctrlKey || ev.metaKey)) return; // a plain wheel keeps scrolling the page
      ev.preventDefault();
      var r = svg.getBoundingClientRect();
      zoom(ev.deltaY < 0 ? 1.15 : 1 / 1.15, ev.clientX - r.left, ev.clientY - r.top);
    }, { passive: false });
    var tools = el("div", "flow-tools");
    [["+", "Zoom in", function () { zoom(1.25); }], ["\u2212", "Zoom out", function () { zoom(0.8); }], ["Fit", "Fit the whole flow", fit],
     ["Full screen", "Full screen", function () { if (document.fullscreenElement) document.exitFullscreen(); else if (box.requestFullscreen) box.requestFullscreen(); }]
    ].forEach(function (b) {
      var btn = el("button", "", b[0]); btn.type = "button"; btn.title = b[1];
      btn.addEventListener("click", b[2]); tools.appendChild(btn);
    });
    box.addEventListener("fullscreenchange", fit);

    // ---- drawing
    function clipTo(r, tx, ty) {
      var cx = r.x + r.w / 2, cy = r.y + r.h / 2, dx = tx - cx, dy = ty - cy;
      var s = Math.min(dx === 0 ? Infinity : r.w / 2 / Math.abs(dx), dy === 0 ? Infinity : r.h / 2 / Math.abs(dy));
      return s === Infinity ? [cx, cy] : [cx + dx * s, cy + dy * s];
    }
    function toggle(id, on) { if (moved) return; if (on) opened[id] = true; else delete opened[id]; render(true); }
    function key(ev, f) { if (ev.key === "Enter" || ev.key === " ") { ev.preventDefault(); f(); } }
    function render(refit) {
      bounds = []; boxes = {};
      var arranged = arrange(itemsOf0());
      whole = { w: arranged.w, h: arranged.h };
      place(arranged.list, 0, 0, 0);
      while (world.firstChild) world.removeChild(world.firstChild);
      bounds.forEach(function (b) {
        world.appendChild(sv("rect", { "class": "flow-bound", x: b.x, y: b.y, width: b.w, height: b.h, rx: 8 }));
      });
      // one line per pair of drawn nodes, however many calls it holds
      var lines = {}, seq = [], labels = [];
      order.forEach(function (e) {
        var a = rep(leaf[e.from]).id, b = rep(leaf[e.to]).id;
        if (a === b) return;
        var k = a + "\n" + b;
        if (!lines[k]) { lines[k] = { a: a, b: b, items: [] }; seq.push(k); }
        lines[k].items.push(e);
      });
      seq.forEach(function (k) {
        var l = lines[k], ra = boxes[l.a], rb = boxes[l.b], back = !!lines[l.b + "\n" + l.a];
        var mx = (ra.x + ra.w / 2 + rb.x + rb.w / 2) / 2, my = (ra.y + ra.h / 2 + rb.y + rb.h / 2) / 2;
        var dx = rb.x - ra.x, dy = rb.y - ra.y, len = Math.sqrt(dx * dx + dy * dy) || 1, off = back ? (l.a < l.b ? 24 : -24) : 0;
        var cx = mx - dy / len * off, cy = my + dx / len * off;
        var p1 = clipTo(ra, cx, cy), p2 = clipTo(rb, cx, cy);
        var allEvents = l.items.every(function (e) { return e.event; });
        var path = sv("path", { "class": "flow-edge" + (allEvents ? " flow-event" : ""), d: "M" + p1[0] + " " + p1[1] + " Q" + cx + " " + cy + " " + p2[0] + " " + p2[1], "marker-end": "url(#flow-arrow)" });
        path.appendChild(sv("title", {}, l.items.map(function (e) { return (e.label || "call") + (e.responsibilities && e.responsibilities.length ? " (for " + e.responsibilities.join(", ") + ")" : ""); }).join("\n")));
        world.appendChild(path);
        var text = l.items.length === 1 ? l.items[0].label : l.items.length + " calls";
        if (text) labels.push(sv("text", { "class": "flow-label", x: 0.25 * p1[0] + 0.5 * cx + 0.25 * p2[0], y: 0.25 * p1[1] + 0.5 * cy + 0.25 * p2[1] - 4, "text-anchor": "middle" }, clip(text, 28)));
      });
      bounds.forEach(function (b) {
        var label = sv("text", { "class": "flow-bound-label", x: b.x + 10, y: b.y + 20, tabindex: 0, role: "button", "aria-expanded": "true" }, "\u2212 " + clip(b.p.label, 30));
        label.appendChild(sv("title", {}, "Collapse " + b.p.label));
        label.addEventListener("click", function () { toggle(b.p.id, false); });
        label.addEventListener("keydown", function (ev) { key(ev, function () { toggle(b.p.id, false); }); });
        world.appendChild(label);
      });
      Object.keys(boxes).forEach(function (id) {
        var r = boxes[id], p = r.p, expandable = p.kids.length > 0 && !r.own;
        var g = sv("g", { "class": "flow-hit" });
        g.appendChild(sv("title", {}, p.label + (expandable ? " (click to open)" : "")));
        g.appendChild(sv("rect", { "class": "flow-node flow-" + p.kind + (p.carrier ? " flow-carrier" : ""), x: r.x, y: r.y, width: r.w, height: r.h, rx: 6 }));
        g.appendChild(sv("text", { "class": "flow-name", x: r.x + 10, y: r.y + 21 }, clip(p.label, 26)));
        g.appendChild(sv("text", { "class": "flow-detail", x: r.x + 10, y: r.y + 39 }, p.kind + (r.own ? " itself" : "")));
        if (expandable) {
          g.appendChild(sv("text", { "class": "flow-name", x: r.x + r.w - 20, y: r.y + 21 }, "+"));
          g.setAttribute("tabindex", "0"); g.setAttribute("role", "button");
          g.addEventListener("click", function () { toggle(p.id, true); });
          g.addEventListener("keydown", function (ev) { key(ev, function () { toggle(p.id, true); }); });
          world.appendChild(g);
        } else if (p.url) {
          var a = sv("a", { href: root + p.url });
          a.appendChild(g);
          world.appendChild(a);
        } else world.appendChild(g);
      });
      labels.forEach(function (t) { world.appendChild(t); }); // over the boxes, so none hides a label
      if (refit) fit(); else apply();
    }
    function itemsOf0() { return tops.map(function (p) { return { p: p, col: p.col }; }); }
    while (box.firstChild) box.removeChild(box.firstChild);
    box.appendChild(svg);
    box.appendChild(tools);
    box.appendChild(el("div", "flow-hint", "Click a system to open it. Drag to pan; Ctrl or \u2318 and scroll to zoom."));
    render(true);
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
