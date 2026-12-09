# Site

What `haya site generate` writes. Flags are in the [CLI reference](cli.md#site-generate); the decision is [ADR033](../adr/ADR033-site-generation.md).
Both tools write identical files.

## Layout

```
index.html           index.json
owners/index.html    owners/<owner>/index.html
systems/index.html   systems/<system>/index.html
apps/<system>/<app>/index.html
capabilities/index.html
explorer/index.html
assets/style.css  assets/app.js  assets/search.json  assets/search.js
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
| Capabilities | Every responsibility of every app, one row per distinct text (trimmed, compared ignoring case, first spelling in app name order shown), rows by text: the applications that provide it (linked, with their system) and the components that carry it. Filterable |
| Explorer | The explorer at components detail, under the same nav bar and search as every other page. The explorer's content security policy blocks external scripts, styles and `fetch`, so this page inlines the nav's styles, its search script and the search data instead of loading `assets/*` |

Names become folders in lower case, ASCII only; two names that slug alike get `-2`, `-3` in name order. An app with no system is under
`apps/_/`. An owner with no apps (named only on an external system) has no page and shows as plain text. Empty metadata is blank.

## Search

Tables get a filter box when they have more than one row; the Capabilities table (`data-filter="always"`) always has one, even with a single row.

`assets/search.json` lists every owner, system, app and capability (`kind`, `name`, `description`, `tags`, `tech`, `url`). `assets/search.js` holds
the same data as `window.HAYA_SEARCH`, because browsers block `fetch` of a local file; `app.js` falls back to `fetch` of the json.
A capability hit opens the Capabilities page at its row (`capabilities/index.html#<id>`): the browser scrolls to it and highlights it (`:target`), and the script clears the filter and unhides the row if needed. A row's `id` is a slug of its text, with `-2`, `-3` for texts that slug alike (`capability` when the text has no letters or digits).

## JSON

Each page's json has `version` (`"0.1"`), `kind` (`overview`, `owners`, `owner`, `systems`, `system`, `app`, `capabilities`, `explorer`) and `path`, then
the page's fields: for example an `owner` has `name`, `types`, `systems` and `apps`. An app object has `name`, `url` and, when set,
`description`, `system`, `owner`, `tech`, `kind`, `tier`, `lifecycle`, `repository` and `tags`; each `...Url` is a path to a page.
An `app` document also has `responsibilities` (`{ description, components }`) and `collaborators` (`{ name, url, tech, description, components }`),
where each component is `{ name, source }`; a collaborator's `url`, `tech` and `description` are those of the app, system or user it names, when
the index knows it. A `capabilities` document has `capabilities`: `{ id, name, apps, components }`, where each app is `{ name, url, system }` (`url` only when the app has a page) and `components` are `{ name, source }`. The `overview` has a `capabilities` count. A capability's search item has `kind` `capability` and the url of the Capabilities page with the capability's `id` as the fragment. Empty fields are left out. Urls end in `index.html`. The format may change between versions while Haya is in beta.

## Content negotiation

`Site.negotiate` (`Haya.Core`) maps a request path and `Accept` header to a page and a format, for the `site serve` command to come:
`application/json` gives json; `text/html`, `*/*`, `text/*` or no header give html; q-values are honoured. A `.json` suffix
(`/owners/x.json`, `/owners/x/index.json`) or `?format=json|html` beats the header. An unknown path is not found, and a header that
allows neither format is not acceptable (406). Nothing serves it yet.
