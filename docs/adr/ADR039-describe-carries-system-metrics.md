# ADR039: A describe file carries what system totals need: the shared types and the unplaced code

Date: 2026-12-14  
Status: Accepted  
Author: dburriss  
Builds on: [ADR038](ADR038-code-metrics.md) (the metrics; its persistence section is superseded here), [ADR023](ADR023-agent-query-index.md) (the index), [ADR027](ADR027-app-and-user-attributes.md) (which app a class belongs to), [ADR033](ADR033-site-generation.md) (the site)

### Context
ADR038 rolls code metrics up from the type graph: an app is the types of its own projects plus the types of shared projects that its annotated classes reach, a system counts
each of its apps' types once, and code in a shared project that no app reaches is `Unplaced`. Only a source analysis has the type graph. A describe file keeps each app's
total (`metrics`) and each class's own, so a site, cache or explorer built **only from describe files** lost three things: the system totals, `Unplaced`, and with them the systems list
columns, the overview's Code summary, `system ls` and `system show` code rows, and the explorer's colouring of system borders. The html explorer also summed the apps' totals for a system
when it had no type graph, which counts a shared type once per app.

What is not additive is small. For apps in disjoint projects the system total is the sum of the apps' totals. The sum goes wrong only for types of projects that belong to no single
app, which several apps count, and for the code nobody counts.

### Options
- **(a) Persist the measured type nodes of each app** in the describe file (every analysed type, with metrics) and rebuild exactly as from source. Exact, and a merge of files can re-derive
  everything. But it is one entry per analysed type per app: thousands of entries, the size of the type graph, in a file that teams commit and that otherwise holds only annotated classes.
  Most of it is not needed, since the types of an app's own projects are disjoint from every other app's and only their sum matters. The types would also need an identity the two analysers
  agree on: the graph `Key` is not one (the C# one is the qualified name, the TypeScript one an absolute path and an offset, and it is documented as never written out).
- **(b) Persist `metrics` and `unplaced` totals per system**, computed by the analyser. Smallest. But a system is not a unit of analysis, a file may hold apps of several systems or only part
  of one, and a merge of files from different teams cannot recompute a system total when two files both count one shared type (it cannot tell that the overlap exists). A merge would have to
  add the totals, which is the double count this exists to avoid, or drop them.
- **(c) Sum the apps' totals** when there is no type graph, and mark it approximate. Zero new data, and exact whenever no types are shared, which is the common case. Wrong, in a way that
  cannot be seen from the file, exactly in the multi-app shared-project case ADR038 set out to get right.

### Decision
**(a), narrowed to the part that is not additive**: persist, per app, only the shared-project types that its total counts, and the unplaced ones. Everything else is the app's `metrics` as before.

The app gets an optional `shared` (describe 0.14, `App.Shared: SharedCode option`):
- `own`: the totals of the app's types in its own projects (`metrics` without the shared types). It cannot be derived by subtraction, because the maxima do not subtract.
- `types`: the measured shared-project types that the app owns or reaches, each `{ name, source, annotated?, metrics }`.
- `unplaced`: the measured shared-project types that no app of the analysis owns or reaches, with the same shape. It is written on every app of the analysis, so any subset of the
  apps (a file split by system, one app dropped) still says what is unplaced; the readers take the set.

`shared` is written only when the analysed code has shared projects with measured types. Without it the app's `metrics` is all its own code. The size is the number of types in shared
projects an app reaches, not the number of types analysed: in the monorepo example, three types.

**A system's total is computed from the described apps**, by one function, `Totals.ofApps`: the `own` of each app (or its whole `metrics` when it has no `shared`) plus the shared types of
all its apps counted once each. `Totals.unplaced` is the unplaced types that no app of the loaded apps has in its `types`. `Graph.ofApps` calls both, so the graph, the index, the site and the
explorer all read the same numbers from the apps, whether those came from a source analysis or from describe files. The analysers fill `shared` where they already fill `metrics`, in
`Index.attribute` (shared Haya.Core code, called by both shells), so there is no analyser-specific work and nothing to keep in step. The type graph of the cache loses its `poolKeys` and its
shared graph: they existed only to carry this, and are replaced by the data on the apps.

**Identity of a shared type** is `(source, name)`, as a component is identified. The type graph `Key` is not used. Two types of one name in one file (nested types of different owners)
count once when read from describe files; that is the only place where a describe-built total can be below a source-built one.

**Merge** (`Merge.apps`, which also reads several describe files): two parts of one app add their `own` and join their `types` and `unplaced` by identity. Apps of different files (teams) are
not joined, but their `types` are, in the system: a type that two files both list under their apps counts once in the system. A type that one file lists as unplaced and another file's app reaches
is placed. This is exact when the files were made from one version of the shared code. When two teams describe different versions, a type whose `source` or `name` changed counts twice,
and nothing in the files can tell; that is accepted as the price of independent files. A file written before 0.14 contributes its whole `metrics` as own code.

**Old files and caches.** Describe files before 0.14 still read: no `shared`, so the system total is the sum of the apps' totals (option (c), without a marker); it is exact unless the file
came from shared projects. Metrics that are absent still read as not measured, never 0. The index format is 0.6, so an older cache is rebuilt once.

### Consequences
- A cache, site, MCP server and explorer built from describe files show the same system totals, `Unplaced`, systems list columns, Code summary and system heat colours as one built from the source, for
  every example (`DescribeMetricsTests`, including the multi-app shared-project monorepo, where the system is smaller than the sum of its apps).
- Describe 0.14. The graph document is unchanged (0.11), but a system node's `metrics` are now the exact totals when the graph is built without a type graph, as the explorer is.
- `Explore.sprintHtmlWith`, `Diagram.generateDiagramWith` and the `withSystemTotals` step are gone: the type graphs no longer feed the html. `TypeGraph.PoolKeys` and `TypeGraph.Shared` are gone.
- `bun run parity` compares the `shared` blocks (numbers masked as for every metric). The C# custom-attributes example keeps its attribute definitions in a project no app owns, where the
  TypeScript twin is one package, so that one describe file is compared without `shared`.
- A describe file made from shared projects is larger by the shared types an app reaches. A very large shared library reached by many apps repeats its types per app; a later version could
  write them once per file if that proves a problem.
- The "falls back to components detail when a describe-built cache holds no members" rule of ADR038 still holds, for describe files at apps detail: they hold no class metrics. It is the
  class panel that falls back, not the system totals.
