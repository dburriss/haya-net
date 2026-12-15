# Site

What `haya site generate` writes. Flags are in the [CLI reference](cli.md#site-generate); the decision is [ADR033](../adr/ADR033-site-generation.md).
Both tools write identical files.

## Layout

```
index.html           index.json
owners/index.html    owners/<owner>/index.html
systems/index.html   systems/<system>/index.html
apps/<system>/<app>/index.html
capabilities/index.html   capabilities/<capability>/index.html
explorer/index.html
assets/style.css  assets/app.js  assets/search.json  assets/search.js
catalog/backstage.yaml  catalog/datadog.yaml  catalog/model.c4
```

Every page except the explorer has an `index.json` beside its `index.html`. Links are relative, so the site works from `file://`
and under any path. Pages are navigable without JavaScript; the script adds the search box and table sort and filter.

| Page | Shows |
| --- | --- |
| Overview | Counts of owners, systems, apps, capabilities and components, with links |
| Owners | Every owner that has apps, with app and component counts and the systems it has apps in |
| Owner | A table of the owner's apps: system, tech, kind, tier, lifecycle, repository |
| Systems | Every system with its description, app count and owners |
| System | Its apps, owners, and what it uses and is used by (rolled up) |
| App | Its metadata, a Responsibilities table (responsibility, the components that carry it with their file) and a Collaborators table (collaborator, its components, its tech, its description), uses and used-by, a link into the explorer |
| Capabilities | Every responsibility of every app, one row per distinct text (trimmed, compared ignoring case, first spelling in app name order shown), rows by text: columns Capability, System and Application, the last two listing one line per app that provides it (the app linked). Filterable; a capability's text links to its page |
| Capability | The text, the apps that provide it, the classes that carry it, and a **Flow** for each providing app: a graph in a box of fixed height (drawn by the site script, [ADR044](../adr/ADR044-interactive-capability-flow.md)) of the collaborators that call in, the classes on the way, and the collaborators it calls, shown first as the systems only and opened by a click into apps and classes, inside system boundaries, followed through the call graph between annotated classes ([ADR018](../adr/ADR018-component-dependencies.md)) and on into the apps and systems its collaborators reach ([ADR043](../adr/ADR043-capability-flows-across-apps.md)), with the same calls as a list under it. A class names its app when the flow spans several. A collaborator is drawn only where it names `Responsibilities` ([ADR045](../adr/ADR045-collaborator-responsibilities.md)): a downstream one with any list, entering the classes of the called app that carry those responsibilities, an upstream one with the drawn capability in its list; one with no list is not in the flow; an `Important` that names the capability is listed on the page and adds no step. Collaborators that carry events are dashed. A capability that nothing calls and that calls nothing says so and draws nothing; a cache built without class dependencies says so and shows the carriers' own collaborators ([ADR042](../adr/ADR042-capability-pages.md)) |
| Explorer | The explorer at members detail (each class with its constructors, members, dependencies and code metrics), or at components detail when the cache was built from describe files that hold no members (`site generate` and `site serve` then say so on stderr), under the same nav bar and search as every other page. The explorer's content security policy blocks external scripts, styles and `fetch`, so this page inlines the nav's styles, its search script and the search data instead of loading `assets/*` |

### Code metrics

When the cache was built with metrics (ADR038), the lists of apps (owner and system pages) and the systems list gain three sortable columns:
`Cognitive/100` (cognitive complexity per 100 lines of code), `Worst method` (the highest cognitive complexity of one method) and
`Annotated` (the share of lines of code that are in annotated classes). A row that was not measured shows `-`; it sorts last in either
direction. Each value is wrapped as `<span class="m" data-sort="N">`, where `N` is the value times 100 as an integer (empty when there is none), and the
sort script orders by it. When nothing listed was measured the columns are not there and the table is as it was without metrics.

The system and app pages end with a `Code Metrics` section holding the roll-up rows that `show` prints; an app's section also has a sortable table of its measured classes (lines of code, cyclomatic, cognitive and worst method; the most cognitively complex first). A class name links to its file in the repository when it is known, and an `Explorer` link on the right of each row opens the explorer on that class. Code Metrics is always the last thing on a page, and the explorer's panel for an app, system or class ends the same way.

The overview adds a Code section (types measured, lines of code, annotated share) when anything was measured, and the overview and the systems list
say `Unplaced: 12 types, 131 lines of code, in shared projects that no app reaches.` when such code exists. The overview figures add up the
systems and the unplaced code; a type reached by apps of two systems counts once in each system, so it counts twice there. These figures are the same
whether the cache was built from the source or from describe files alone: a [describe file](describe-format.md) from 0.14 carries the shared types and the unplaced code ([ADR039](../adr/ADR039-describe-carries-system-metrics.md)). A file from before 0.14 gives a system the sum of its apps, which counts a shared type once per app.

Names become folders in lower case, ASCII only; two names that slug alike get `-2`, `-3` in name order. An app with no system is under
`apps/_/`. An owner with no apps (named only on an external system) has no page and shows as plain text. Empty metadata is blank.

## Search

Tables get a filter box when they have more than one row; the Capabilities table (`data-filter="always"`) always has one, even with a single row.

`assets/search.json` lists every owner, system, app and capability (`kind`, `name`, `description`, `tags`, `tech`, `url`). `assets/search.js` holds
the same data as `window.HAYA_SEARCH`, because browsers block `fetch` of a local file; `app.js` falls back to `fetch` of the json.
A capability hit opens the capability's page (`capabilities/<id>/index.html`). A capability's `id` is a slug of its text, with `-2`, `-3` for texts that slug alike (`capability` when the text has no letters or digits); it is the row's `id` on the Capabilities page too, so `capabilities/index.html#<id>` still scrolls to and highlights the row.

## JSON

Each page's json has `version` (`"0.1"`), `kind` (`overview`, `owners`, `owner`, `systems`, `system`, `app`, `capabilities`, `capability`, `explorer`) and `path`, then
the page's fields: for example an `owner` has `name`, `types`, `systems` and `apps`. An app object has `name`, `url` and, when set,
`description`, `system`, `owner`, `tech`, `kind`, `tier`, `lifecycle`, `repository` and `tags`; each `...Url` is a path to a page.
An `app` document also has `responsibilities` (`{ description, components }`) and `collaborators` (`{ name, url, tech, description, components }`),
where each component is `{ name, source }`; a collaborator's `url`, `tech` and `description` are those of the app, system or user it names, when
the index knows it. A `capabilities` document has `capabilities`: `{ id, name, url, apps, components }` (`url` is the capability's page), where each app is `{ name, url, system }` (`url` only when the app has a page) and `components` are `{ name, source }`. A `capability` document has the same `capability` object and `flows`, one per providing app: `{ app, callGraph, nodes, edges }`, where `callGraph` is false when the index holds no dependencies between classes, each node is `{ id, column, kind, name, detail, app, system, entity, url }` (`app` is the app a class is in, `system` the system the node is in, `entity` is `class`, `app`, `system` or `user`) (`kind` is `caller`, `class`, `carrier` or `callee`; `column` counts from the left, 0 being the callers) and each edge is `{ from, to, label, event }` (`label` is what the call carries or `via` the unannotated types in between; `event` is only there when true). The `overview` has a `capabilities` count. A capability's search item has `kind` `capability` and the url of the Capabilities page with the capability's `id` as the fragment. The entries of the `owner`, `system` and `systems` app and system lists have the same optional `metrics`; the `overview` has `metrics` (all measured code) and `unplaced` (a `metrics`-shaped object), and the `systems` document has `unplaced`, each only when there is something to show. A `system` and an `app` document also have a `metrics` object when the code was measured: the raw sums of its types (`types`, `annotatedTypes`, `annotatedLloc`, `loc`, `lloc`, `cc`, `cogc`, `methods`, `maxCc`, `maxCogC`, see [ADR038](../adr/ADR038-code-metrics.md)), and their pages show the same figures as the `show` commands do. An `app` document also has `classes`, one `{ name, source, url, explorer, metrics }` per measured class (`explorer` is the explorer's address for the class) (the class's own `loc`, `lloc`, `cc`, `cogc`, `methods`, `maxCc`, `maxCogC`), most cognitively complex first. Empty fields are left out. Urls end in `index.html`. The format may change between versions while Haya is in beta.

## Content negotiation

`Site.negotiate` (`Haya.Core`) maps a request path and `Accept` header to a page and a format; [`haya site serve`](cli.md#site-serve) uses it:
`application/json` gives json; `text/html`, `*/*`, `text/*` or no header give html; q-values are honoured. A `.json` suffix
(`/owners/x.json`, `/owners/x/index.json`) or `?format=json|html` beats the header. An unknown path is not found, and a header that
allows neither format is not acceptable (406).

### Served responses

`Serve.respond` (`Haya.Core`) builds every response, so the .NET tool and the Bun CLI answer the same. Decision: [ADR034](../adr/ADR034-site-serve.md).

- **Methods.** `GET`, and `HEAD` (the `GET` status and headers with no body). Any other method is 405 with `Allow: GET, HEAD`. With `--cors`, `OPTIONS` is a preflight (below) and `Allow` is `GET, HEAD, OPTIONS`.
- **Status codes.** 200 for a known page or asset; 404 for an unknown path; 406 when `Accept` allows neither html nor json; 405 as above. 404 and 406 have a short `text/plain; charset=utf-8` body.
- **Page headers.** `Content-Type` is `text/html; charset=utf-8` or `application/json; charset=utf-8`, and `Vary: Accept`. The 404 and 406 of a page path also carry `Vary: Accept`.
- **Catalogs.** `catalog/backstage.yaml` and `catalog/datadog.yaml` are the output of `haya backstage` and `haya datadog` (YAML) for the same apps, linked from the Overview page (shown when there is at least one app) and served as `application/yaml; charset=utf-8`. `catalog/model.c4` is the output of `haya likec4` (single file) for the same apps, including a `capability_<slug>` sequence view per capability with calls (ADR046), served as `text/plain; charset=utf-8`.
- **Assets.** `assets/style.css` is `text/css`, `assets/app.js` and `assets/search.js` are `text/javascript`, `assets/search.json` is `application/json`, all `; charset=utf-8`. Assets ignore `Accept` and send no `Vary`.
- **Only known routes.** Pages and the four assets are served from memory, nothing is read from disk by path, so there is no path traversal.
- **CORS (`--cors`).** Every response carries `Access-Control-Allow-Origin: *`. `OPTIONS` answers 204 with `Access-Control-Allow-Origin: *`, `Access-Control-Allow-Methods: GET, HEAD, OPTIONS`, `Access-Control-Allow-Headers: Accept` and `Access-Control-Max-Age: 600`. Without the flag there are no `Access-Control-*` headers.
- **Content-Length.** Core does not set it; each server sets it from the body it writes (for `HEAD`, from the body `GET` would send).
- **Staleness.** A request may start a check of the source files, at most once every 2 seconds. When the sources are newer than the cache, one rebuild runs (concurrent requests share it) and the request is answered from the new site. A failed rebuild keeps the previous site, logs to stderr, and is not retried until the newest source file changes again.

### Differences between the stacks

The bodies, status codes and the headers above are the same (`bun run parity` compares them). These are not:

- Bun normalises dot-segment paths before routing, so `/a/%2e%2e/index.json` is answered as `/index.json` on Bun and is 404 on .NET. Both serve only known routes, so neither can reach anything else.
- Bun adds a `Date` header; .NET (`HttpListener`) adds a `Server` header.
- A `POST` without a body is answered 411 by .NET's `HttpListener` before Haya sees it; Bun answers 405.
- While rebuilding, requests wait for the new site on both stacks. On Bun this is because the analysis is synchronous and blocks the event loop; on .NET requests await the shared rebuild.
