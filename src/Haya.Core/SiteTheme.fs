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
/* a wide flow may use the whole window, not just the page column */
.flow-wrap { overflow-x: auto; margin: 8px calc(50% - 50vw); padding: 0 24px; }
svg.flow { max-width: none; font: 12px system-ui, -apple-system, "Segoe UI", sans-serif; }
svg.flow .flow-node { fill: var(--card); stroke: var(--line); stroke-width: 1.5; }
svg.flow .flow-carrier { stroke: var(--accent); stroke-width: 2; }
svg.flow .flow-caller, svg.flow .flow-callee { fill: var(--head); }
svg.flow .flow-name { fill: var(--fg); font-weight: 600; }
svg.flow .flow-detail, svg.flow .flow-label { fill: var(--muted); }
svg.flow .flow-label { paint-order: stroke; stroke: var(--bg); stroke-width: 4px; }
svg.flow .flow-edge { fill: none; stroke: var(--muted); stroke-width: 1.5; }
svg.flow .flow-event { stroke-dasharray: 5 4; }
svg.flow .flow-head { fill: var(--muted); }
svg.flow a { cursor: pointer; }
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

    let js = jsHead + "\n" + jsSearch + "\n" + jsTables

    /// The nav's search alone, for the explorer page (which cannot load `assets/app.js`): reads `data-root` from the body and
    /// the search index from `window.HAYA_SEARCH`, so the page inlines that before this.
    let navJs = jsHead + "\n" + jsSearch + "})();\n"
