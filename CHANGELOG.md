# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

> Semantic Versioning will only be applied once the project reaches a stable v1.

## [Unreleased]

## [0.9.0] - 2026-12-17

### Added
- Every capability of the site has a page of its own (`capabilities/<id>/index.html` and `index.json`, ADR042): its providing apps, the classes that carry it, and a flow diagram of who calls in and what it calls, followed through the call graph between annotated classes (ADR018). The diagram is inline svg, so it needs no script; the same calls are listed under it. Without class dependencies (describe without `--detail members`) only the carriers' own collaborators are shown, and the page says so.

- A capability's flow continues across apps and systems (ADR043): a collaborator that is an app or a system, or a queue or topic that other apps consume from, leads on into the classes that take the call and what they call, up to 6 apps deep. A class says which app it is in when a flow spans more than one.

- `Collaborator`, `User` and `Important` take an optional `Responsibilities` list (C# `Responsibilities = ["Takes payment"]`, TypeScript `responsibilities: ["Takes payment"]`) that names responsibilities by text, trimmed and case-insensitive like capabilities (ADR045). On a downstream collaborator it names the called app's responsibilities the call uses, so the capability flow continues into the classes that carry them; on an upstream collaborator or a `User` it names this app's responsibilities the call serves. A collaborator that names no responsibility is not drawn in a capability's flow: a downstream one needs a non-empty list, an upstream one needs the capability drawn (or a text the caller's downstream link names) in its list, and the name matching of ADR043 is gone, so every drawn call must name its capability. A list naming a text the called app does not carry draws the app or system but enters no class. On `Important` it marks the class noteworthy for those capabilities (capability page, explorer, `show`) and adds no flow step. A name no app has is a warning. The describe format is 0.16 (`responsibilities`, optional; older files read as empty) and the index format is 0.9 (an older cache is rebuilt with `--refresh` or `haya cache build`).

- `haya likec4` adds a view per capability (ADR046): a `dynamic view capability_<slug>` titled `System / Capability` so LikeC4 groups them in a folder per system, and its Diagram | Sequence toggle switches the same view between a graph and a sequence. A system's own view is titled `System / Overview`, so it sits in that folder too. Its steps are the capability's flow between apps, systems and users, titled `Label · Responsibilities` (events end ` (event)`). A capability with no calls has no view; with `--system` only capabilities whose participants all remain are kept; the flow stops at 6 app hops. Open it with `npx likec4 start`. The site's `catalog/model.c4` has the views too.

### Changed
- The org-explorer example's describe files are generated from real code: `examples/org-explorer/generate-describe.sh` describes the C# organisation in `evals/sample-data` (tags, collaborator `Responsibilities`, users, `[System]`, shared projects `Ordering/Common` and `Billing/Contracts`) with measured code metrics. The metrics and the Code summary now come from code rather than invented numbers, the apps that were Node.js or React say `.NET 10`, and a repository is written as a URL. The sample data's checks (`check.ts`) compare repositories and tags in normalised form, `code-check.ts` allows the additive annotations (and the shared projects) while still guarding the architecture, and the answers of the architecture and blast checks are unchanged.
- `haya likec4` now analyses at members detail (C# and TypeScript), which the capability flows need, so it is slower than before on large codebases. There is no flag.
- A capability's flow is drawn as a graph in a box of fixed height (pan, zoom, fit, full screen), with a boundary round the apps of an opened system: it starts with the systems only (upstream, the capability's own, downstream) and a click opens a system into its apps and an app into its classes (ADR044). The diagram is drawn by the site's script; the list of calls under it is unchanged. The flow json nodes gain `system` and `entity`.
- A class's link to a collaborator has the direction of the class (ADR043); before, a call that both apps declared gave the class at each end both directions. The index format is 0.8 (an older cache is rebuilt once).
- The rows of the Capabilities table link to the capability's page, and a capability's search hit opens that page instead of the table row. The rows of the `capabilities` json gain a `url`.

## [0.8.0] - 2026-12-15

### Added
- A system can be described (ADR041): a description, an owner and a repository for the system as a whole, which every renderer (LikeC4, Mermaid and the CRC's level 1 diagram, the html explorer, the query commands and the site, Datadog) shows instead of "No description". Declare it with the new `[System("Shop", Description = ..., Owner = ..., Repository = ...)]` attribute on any class or assembly (TypeScript: `@System({ name, ... })` or a top-level `system({ name, ... })`), or in the `systems` section of the config files (`{ "systems": { "Shop": { "description": "..." } } }`, also `haya config set systems.Shop.description "..."`). The attribute wins per field and the configuration fills what it leaves empty; several declarations of one system take the first non-empty value and warn about a different one. A system that no app or collaborator is in is ignored, with a warning for an attribute. Backstage gets a `Domain` entity for a described system.
- An app that names no repository takes the repository of its system before `repository.default` (ADR037); an app's own repository always wins.
- `haya likec4` exports the systems, apps, users and relationships as a LikeC4 model (`.c4`) (ADR040): one file (`./model.c4`) or `--layout split` into `specification.c4`, `model.c4` and `views.c4`, and `--system <name>` to keep one system, its apps and what they connect to directly. Classes and members are not exported. Both the C# and the TypeScript tool have it.

- The site overview offers the LikeC4 model (`catalog/model.c4`) for download next to the Backstage and Datadog catalogs.

### Changed
- The describe format is version 0.15 (an optional top-level `systems`) and the index format is 0.7 (an older cache is rebuilt once). Older describe files are still read.

## [0.7.0] - 2026-12-14

### Changed
- A describe file carries what system totals need (ADR039). Describe 0.14 adds an optional `shared` to an app: its own totals, the measured types of shared projects it counts, and the unplaced ones. A cache, site, MCP server or explorer built from describe files alone now shows the system totals, `Unplaced`, the systems list columns, the overview's Code summary, `system ls` and `system show` code rows and the explorer's system colours that a build from the source shows, with a type that several apps share counted once in its system. Merging describe files joins shared types by source and name. Describe files before 0.14 still read: a system is then the sum of its apps.
- The index format is 0.6 (an older cache is rebuilt once). The type graphs of a cache no longer have `poolKeys` or a shared graph; `Explore.sprintHtmlWith` and `Diagram.generateDiagramWith` are gone (the type graphs no longer feed the html).
- The org-explorer example has code metrics at every level, including a shared project in Ordering and Billing and code that no app reaches, so the published site shows the Code summary and the metric columns.

## [0.6.0] - 2026-12-14

### Added
- `haya repo` explores repositories: `repo ls`, `show`, `uses`, `used-by` (with `--expand`), derived from the `Repository` of the apps like `owner` is from their owner. A repository is named `org/repo` and carries its url, with a slug expanded by the repository settings (ADR037) and `.git` and a trailing `/` dropped; apps with none are `(unknown)`. `uses` and `used-by` roll up edges to other repositories, so links across repositories show. `ls` and `find` take `--repo` (the MCP `find` takes `repo` and every `entity` list accepts `repo`), `find` has a Repos group, and the names complete in the shell.
- Code metrics (ADR038): lines, lines of code, cyclomatic and cognitive complexity, measured the same way in C# and TypeScript. `describe --metrics` writes them for each app (over all its analysed types) and, with `--detail members`, for each annotated class. The cache is built with them, so `app show`, `system show` and `type show`, the site pages and their json, and the MCP tools show the roll-up, the typical method, the density per 100 lines of code and the annotated share. Averages are taken from the raw sums, never averaged. Test code is not measured. In a project that holds several apps, a type counts in each app whose annotated classes reach it, and a system counts each type once. `diagram -f html` measures too.
- The html explorer can colour system and app borders by a code metric: a **Colour by** button group (None, Density, Worst, Size) ranks the systems, and the apps, by cognitive complexity per 100 lines of code, the worst method or lines of code (percentile rank, plain below the median, deepest red for the top; a level with fewer than 3 measured, or all equal, stays plain). It replaces the apps + relationships colour while chosen; lines keep theirs. The panel of an app or system shows the code rows and a class its metrics line. The choice is in the address (`metric=`). The graph document is version 0.11 (optional `metrics` on app and system nodes and on components).
- The html explorer's system metrics are the same totals as `system show` (a type several apps share is counted once), on both stacks; the TypeScript `diagram -f html` also measures the code now, as it was meant to.
- `ls` and `find` take `--sort <name|density|density-cc|worst|size|types|annotated>` with `--asc` and `--desc` (the MCP `find` takes `sort` and `descending`), so `haya app ls --sort density` lists the most complex apps first. Rows of apps and systems show `cog/100`, the worst method and the annotated share (JSON: a raw `metrics` object), and `system ls` ends with the code in shared projects that no app reaches (`unplaced`).
- The site's lists of apps and systems have sortable `Cognitive/100`, `Worst method` and `Annotated` columns when code was measured (json: `metrics` on each entry), and the overview has a Code summary. The overview and the systems list state the code no app reaches (`Unplaced: ...`, json `unplaced`).

- `site generate` and `site serve` always build the explorer at members detail (classes with their constructors, members, dependencies and code metrics); there is no flag. A cache built from describe files without members falls back to components detail and says so on stderr. An app page has a table of its measured classes, each linking to its source file and to the explorer (json: `classes`), and Code Metrics is the last section of every page.

### Changed
- The describe format is version 0.13 (optional `metrics`) and the index format is 0.5. An older cache is rebuilt once; older describe files are still read.
- The type graph a cache holds has a shared graph for the types of projects that belong to no single app. It makes no entities.

## [0.5.0] - 2026-12-10

### Added
- `repository.baseUrl` (default `https://github.com`) and `repository.default` settings, and the `HAYA_REPOSITORY__BASEURL` and `HAYA_REPOSITORY__DEFAULT` variables. The base URL
  is where a slug `owner/name` lives (GitHub Enterprise, a self-hosted server with a prefix); the default is the repository of an app that names none (never a collaborator).
  An app's own `Repository` wins. A warning is printed when the owner of a slug is also the last segment of the base. See ADR037 and the configuration reference.

### Changed
- The html explorer's search box is a combobox: Up/Down move a highlight through the results while focus stays in the input, and Enter opens the highlighted one (the first by default).
- A repository slug is resolved to a full URL when the apps are built, so describe output and the cache hold URLs and render the same without the config file. After changing the settings, rebuild the cache (`haya cache build`).
- The describe format is version 0.12. No key changed; `repository` values are full URLs. Older files are still read, and the site still expands their slugs against github.com.
- Datadog `codeLocations` includes apps that gave a slug (it is a URL by then).
- `Merge` compares repositories after resolution, so a slug and its full URL are no longer reported as a conflict.
- Source links on the site are relative to the analysed root, so with a default repository, analysing a subfolder of a monorepo gives wrong links.

## [0.4.0] - 2026-12-10

### Added
- The generated site offers the Backstage and Datadog catalogs for download: `catalog/backstage.yaml` and `catalog/datadog.yaml` (the same YAML as `haya backstage` and `haya datadog`), linked from the Overview page. `site serve` serves them too.
- The generated site links each component to its source file on GitHub (`<repository>/blob/HEAD/<source>#L<line>`), as the CRC does. The repository is the app's `Repository`: a URL, or an `owner/name` slug (taken to be on github.com). The source is relative to the analysed root, so links are right when that is the repository root. Also `url` on components in the JSON.
- A spinner with a phase label (`Opening X`, `Analysing X`, then a `✔`/`✘` line) on stderr while `crc`, `describe`, `diagram`, `backstage`, `datadog`, `cache build`, the explore verbs' cache build,
  `site generate` and the initial build of `site serve` run (C# and TypeScript). Only on a terminal that is not `TERM=dumb`; stdout and the output off a terminal are unchanged. `NO_COLOR` removes the colour only.
  The TypeScript analyser now runs in a Worker so the spinner can animate. See ADR035 and ADR036.
- `haya site serve` (C# and TypeScript) serves the site over http from memory: html for browsers and json for tools from the same url, chosen by the `Accept` header, a `.json` suffix or `?format=json`
  (406 when neither is acceptable; `GET` and `HEAD` only). Flags: `--port` (default 8080), `--host` (default 127.0.0.1), `--cache`, `--input`, `--refresh`, and `--cors`, which is off by default and adds
  `Access-Control-Allow-Origin: *` and answers preflight requests. The site rebuilds itself on the next request after the sources change. See ADR034 and the site reference.
- `haya site generate` (C# and TypeScript) writes a static site: owners, systems, apps and capabilities pages (every responsibility with the apps that provide it) with navigation and search, the explorer, and the
  same data as json beside each page. Owners with no apps get no page. The folder comes from `-o`, `site.output` or `output.path`.
  See ADR033 and the site reference.

### Changed
- The html explorer tells a system known only from collaborators apart from an external one: a collaborator system inside the organisation is drawn solid with the plain system glyph (no app count) and labelled "collaborator system", and only a system with the `External` relationship is dashed with the external glyph, as for users. The legend and panel text say which is which.

## [0.3.0] - 2026-12-09

### Added
- `app ls --edges` (CLI, C# and TypeScript) and `edges` on the MCP `find` add the names each app uses to its row: the set `app uses <name>` lists at
  depth 1, so a question over every dependency is one call instead of one `uses` per app. Compact rows end with ` -> A, B`, JSON rows get `usesNames`.
  Apps only; rejected on the other kinds. The cache is unchanged. See ADR032.

### Changed
- `--depth` (CLI) and `depth` (MCP `relations`) take any whole number of 1 or more, or `all` to follow `uses`/`used-by` to the end of the chain (each entity once).
- The system context diagram (`diagram`, `crc --c4`) declares a system that a collaborator with relationship `Owned` or `Shared` names; it was related to but never declared, so Mermaid failed to render the diagram.
  The JSON `depth` is the string `"all"` then. Apps and types only; systems and owners stay one level.
- `find` (CLI, C# and TypeScript): terms are optional when a filter is given, as the MCP `find` already allowed. `haya find --kind database` lists the matching
  apps; with neither terms nor filters it is still an error.

### Fixed
- Mermaid diagrams (`diagram`, `crc --c4`) no longer break when a name, description, technology or protocol has punctuation: every text is a quoted string (the system and user names in the system context diagram were not), a `"` inside one is written as `#quot;`, line breaks become spaces, and system ids are plain `a-z0-9_`.
- An invalid `--depth` now says what is valid and points to `impact` for the apps and teams a failure reaches.
- MCP `find`: `app` combined with `appKind`, or `entity=app` with `app`, now explain that `app` filters types by their app (not an app name), and
  point to `system` and to the name as a term.
- A name with a qualifier that matches nothing (`storefront_content_cms/ContentCms`, an id slug typed as `System/App`) now gets "Did you mean" suggestions
  by the last part, in the CLI and the MCP tools, instead of a bare "No app".
- `crc`: the Collaborators table has one row per name. A collaborator or user declared on several classes was repeated, and a declaration
  without a description left its row blank. Rows are grouped by name (case-insensitive) and list each distinct component and description.

## [0.2.1] - 2026-12-08

### Added
- Connection counts on apps in `ls`, `find` and the MCP `find`: `uses`, `used-by` and `users` (the people, mobile apps and agents that use it), equal to
  what `app uses` and `app used-by` list (users apart from `used-by`). New filters `--unused` (used-by 0) and `--no-uses` (uses 0) on the CLI (C# and
  TypeScript), and `unused` and `noUses` on the MCP `find`, answer "which apps does nothing depend on" in one call. JSON rows get `uses`, `usedBy`
  and `users`. The cache is unchanged. See ADR031.

### Changed
- **Breaking:** `impact --through-events` no longer reads the data description (the publish verbs heuristic, `Index.isPublish`) and no
  longer requires the broker to be an `[App(Kind = AppKind.Queue)]`. Mark the links with `Interaction` instead; without it the
  command follows plain dependents only and says so.
- A consumer's link to its broker is now stored from the consumer to the broker, like a publisher's: `app uses Consumer` lists the
  broker (it showed nothing), and `app used-by Broker` lists the publisher and the consumers.

### Fixed
- MCP argument type errors now show the value received, for example `Argument 'unused' must be true or false (got "yes").`, so a client can see what it sent wrong.
- MCP tools accept the strings `"true"` and `"false"` (any case, surrounding spaces ignored) for boolean arguments (`unused`, `noUses`, `full`,
  `expand`, `throughEvents`), as models often send them; before, `find` refused `unused: "true"`. Other values are still refused and the schemas still say boolean.
- A collaborator with no `System` that names an app declared in another system is now that app, not a second node of the same name in the
  owner's system. Its system is the app of that name in the owner's own system when there is one, else the only one elsewhere, else the owner's
  system as before (an app in another repository). Rendering decides this once the apps are merged, so describe files are unchanged.
- `Owner`, `Repository` and `Kind` on a collaborator now reach the graph. Collaborators that name the same app or
  system are merged, the first value of each field winning, so a later declaration's owner is no longer dropped; a collaborator in
  another system gives that system its owner (impact no longer lists it under `(unknown)`); and a collaborator's `Kind` is the kind
  of the app it declares.
- `impact --through-events` listed the broker itself as an affected app (hop 2). It is now only named as the way through.
- The stale cache note looked only at the solution file, which editing an annotation never touches. It now compares the cache with the
  newest source file under its inputs (`.cs`, `.fs`, `.ts`, project files; not `bin`, `obj`, `node_modules`) and names it. A cache
  with 0 entities says so instead of answering "No matches".
- A misspelt enum member or property on a C# attribute (`AppKind.Web`, `Important(Reason = ...)`) no longer crashes with a
  NullReferenceException. It is an error naming the attribute, the property and the file, line and column. The same location
  is given for a `[User]` with no name.

### Added
- `Interaction` on `Collaborator` (`Unspecified`, `Publishes`, `Consumes`; TypeScript `interaction: Interaction.Publishes`). `Publishes`
  implies `Downstream` and `Consumes` implies `Upstream`; a `Direction` that says the opposite is an error with a file and line, and a
  `User` may not have one. `haya app impact --through-events` (and `system impact`, and the MCP `impact` tool) now follows a publisher
  to everyone who consumes from the same queue, topic, broker, app or system, over several hops: a consumer that publishes carries the
  walk on. The broker needs no `[App]` or `Kind = AppKind.Queue`. When a queue app has links with no interaction, the command adds a
  note saying so and what to add. Describe format 0.11, graph format 0.10, cache index 0.4 (an older cache is rebuilt). The
  examples have a publisher, a consumer and a broker that is only a collaborator. See [ADR030](docs/adr/ADR030-collaborator-interaction.md).
- The TypeScript CLI has the explore commands: `system|app|owner|type ls|show|uses|used-by|impact`, `find` and `cache build|clear`, with the same
  flags, output, exit codes and `.haya/cache` format as the .NET tool (a cache built by either is read by the other), and a parity check
  against it. Search is lexical only (no Ferret: `--search hybrid` is an error), and there is no `haya mcp` or shell completion yet. See
  [Query commands](docs/reference/cli-query.md#typescript-cli).
- `Tags` on `App`, `Responsibility`, `Important`, `Collaborator` and `User` (TypeScript `tags: [...]`): free-form labels, normalised
  to lowercase and sorted. The html explorer's search finds them (`#pci` or `tag:pci` looks only at tags, apps and classes), and the panel
  shows them as chips you can click to search. `--tag` filters `app ls`, `type ls` and `find` (MCP: `tag`), and an app's tags are written
  to Backstage and Datadog as `metadata.tags`. Describe format 0.10, graph format 0.9; older documents are still read. See
  [ADR029](docs/adr/ADR029-tags.md).

### Changed
- `haya app impact` and `system impact` (and the MCP `impact` tool) now report the users of the app, or of any affected app: the
  people, agents and mobile apps declared with `[User]`. They are listed apart (`used by 1 user: Customer (Person)`; compact `users:`
  block; JSON `users: [{ entity, uses }]`, additive, `"schema": 1`) and are not counted as apps or teams. Before, an app used only by
  a user read as "0 apps, 0 teams". See [ADR023](docs/adr/ADR023-agent-query-index.md).
- A class that names no app, in a project that declares several apps (or none, in a solution with several), is no longer left out
  at once: it belongs to every app whose classes reach it, directly or through other classes or types without an attribute. It
  is still a warning when no app reaches it. A class that carries `[App]` is now a component of its app, and a `[User]` on it
  goes with the app it declares. See [ADR027](docs/adr/ADR027-app-and-user-attributes.md).
- **Breaking:** `Meta` is renamed `App` (C# `[assembly: App(...)]`, `AppDefaults`; TypeScript `app({...})`, `defineApp`), and `AppName` is
  renamed `Name` (TypeScript `appName` is now `name`) on `App` and `Collaborator`, their `*Defaults` and the descriptors. `Technology`
  is unchanged. See [ADR027](docs/adr/ADR027-app-and-user-attributes.md).
- **Breaking:** describe format 0.8: `appName` is `name` and an app's `meta` block is `app`. Documents written as 0.7 or earlier are still
  read; `haya describe` writes the new keys. The cache index is version 0.2, so an existing `.haya/cache` is refused and must be
  rebuilt (`haya cache build`).
- The explorer says `[App]` where it said `[Meta]`.
- A user can be declared with the new `User` attribute: upstream, no system, a person unless told otherwise (`Agent` and `MobileApp`
  too). `Collaborator(Kind = AppKind.Person)` (TypeScript `@Collaborator({ kind: AppKind.Person })`) stays valid and is a user as
  well; it says what a collaborator may, so a person the application notifies is still written that way. Describe documents that
  have a collaborator of `kind: Person` are read as users.
- **Breaking:** graph format 0.7 renames the node kind `person` to `user`. The query layer's entity kind and id prefix go the same way
  (the ids `person:...` are `user:...`, and `find` and `show` say `user`), so a `.haya/cache` built before should be rebuilt.

### Deprecated
- `Meta` and `MetaDefaults` (C#, marked `[Obsolete("Use App")]`) and `meta()`/`defineMeta` (TypeScript, `@deprecated`). They are read
  exactly like `App` (with `AppName`/`appName` for the name) and will be removed in a later version.

### Added
- `Important` (C# `[Important(Description = "why")]`, TypeScript `@Important({ description, app? })`): marks a class worth surfacing without writing a CRC
  card. It is a component of its app, shown in the explorer and the Mermaid component diagram at `--detail components` and `members`, with
  the description in the explorer panel, and listed by `type ls` and `find`. The CRC document gets a "Noteworthy components" table
  (Component, Description) for an app that has any. It is placed in an app as `Responsibility` is, and is left out of Backstage and
  Datadog for now. `ImportantDefaults` (C#) and `defineImportant` (TypeScript) make custom attributes. Describe format 0.9 (an optional
  `importants` array per app; older files still load), graph format 0.8 (an optional `important` array on components) and cache index
  0.3 (rebuild an existing `.haya/cache` with `haya cache build`). See [ADR028](docs/adr/ADR028-important-attribute.md).
- A [monorepo example](examples/monorepo), in C# and TypeScript: one project holding three apps (`StorefrontApi`, `OrderWorker` and
  `AdminPortal`), each class naming its app with `App =`, with users of each kind, apps that call each other, and a class that belongs
  to two apps. `bun run parity` compares the two. New how-to:
  [Document several apps in one project](docs/how-to/document-several-apps-in-one-project.md).
- `User` (C# `[User("Customer", ...)]`, TypeScript `@User("Customer", {...})`): whoever or whatever uses an application, as a collaborator
  preset that is always upstream and has no system. `Kind` is `Person` (the default), and the new `AppKind.Agent` (an AI agent) and
  `AppKind.MobileApp`. It goes on any class: on a screen or controller it attaches to that class, on the class that carries `[App]` to the
  application as a whole. Users of the same name are one user, with the first description in source order, and `Description` is the user
  while `DataDescription` is the arrow, labelled in the diagrams like any collaborator's. `UserDefaults` (C#) and `defineUser`
  (TypeScript) make custom user attributes. C4 draws an agent or a mobile app as a `System` tagged `[AI agent]` or `[Mobile app]`; the
  explorer gives each kind its own glyph and lists, on the user's panel, the app and class each arrow goes to. Backstage and Datadog
  leave users out. See [the reference](docs/reference/attributes.md#user) and [ADR027](docs/adr/ADR027-app-and-user-attributes.md).
- Several applications per solution (C#) or project (TypeScript). `App` goes on a class (C# `[App(...)]`, TypeScript `@App({...})`), once per
  application; the assembly-level `[assembly: App(...)]` and the top-level `app()` stay as the shorthand for a project with one.
  A responsibility or collaborator belongs to the application of its own project (C# assembly; the folder of the nearest `package.json`
  in TypeScript), a project with no application joins the solution's only one, and an explicit `App =` (TypeScript `app`) on
  `Responsibility` and `Collaborator` places a class in any declared application. A class that cannot be placed is a warning and is left
  out; two applications with the same name are an error. A class that carries only `[App]` is not a component. Both examples have a
  second application, and the type graph and the cache index are shared out per application. See
  [ADR027](docs/adr/ADR027-app-and-user-attributes.md) and the [attributes reference](docs/reference/attributes.md).
- `haya mcp` serves four tools to coding agents over stdio (Model Context Protocol): `find`, `show`, `relations` and `impact`, with
  names rather than ids, in-band resolution and completeness lines, and errors as answers. It reads the cache (`--cache`, `--input`,
  `--refresh`) and builds it on the first question when there is none. C# only: `Haya.Bun` has no server yet. See
  [ADR026](docs/adr/ADR026-mcp-server.md), the [MCP tools reference](docs/reference/mcp-tools.md) and
  [Use Haya with an AI coding agent](docs/how-to/use-haya-with-an-ai-agent.md).
- Query commands for exploring an analysed solution from the terminal: `haya system|app|owner|type ls|show|uses|used-by`, `impact` on
  `system` and `app`, `haya find <terms>` and `haya cache build|clear`. Names, not ids, with `System/App` to disambiguate; filters
  (`--system --owner --lifecycle --tier --kind --tech --app`); `--format auto|text|compact|json` (`auto` is compact when piped);
  exit code 2 when a name does not resolve; the first query builds the cache (`.haya/cache`) from `--input`, `cache.inputs` or the single `.sln`;
  `--cache <dir>` picks another directory; `haya cache clear` deletes it (only if it holds an `index.json`);
  names complete from `names.txt`. New `cache.path` and `cache.inputs` settings. C# only: the TypeScript CLI does not have them
  yet. See ADR023, ADR024 and the [query reference](docs/reference/cli-query.md).
- `haya completions <shell>` prints a completion script for bash, zsh, fish, powershell or nushell. Names complete per noun (`app` apps
  and `System/App`, `system` systems, `owner` owners; not types), and nothing is offered when more than the new `completion.max` setting
  (default 20, `0` for no cap) match. See [Enable shell completion](docs/how-to/enable-shell-completion.md).

### Fixed
- `app ls`, `app show` and the other query views showed the first `[Responsibility]` of an app instead of its own `[App]` `Description`.
  The app's description now leads, and a responsibility is the fallback only when the app has none. `app show` lists the
  responsibilities next to it.
- TypeScript: a local type alias is followed when walking dependencies (`type Gate = CardGateway`, then a `Gate` parameter), so a class reached through an alias is no longer left out of an app with several apps. Free functions and dynamic `import()` are still not followed (ADR018).
- The classes of a C# project are read in the order of the source (file path, then position in the file), not in the order the file
  system listed the files. With several files in a project, `describe`, `crc` and the diagrams could list an app's classes in a
  different order on another machine, and differently from the TypeScript tool.
- Query commands and `haya mcp` resolve an id without its kind prefix: `ordering_orders_db` works like `app:ordering_orders_db` (also `sys:` and `type:`). The whole slug must match, an exact name still wins over a bare id, and printed ids keep their prefix.
- `haya mcp`: `find` lists without terms: `entity=app` (or any kind) or a filter alone lists everything that matches, `*` counts as no terms, and a truncated list says how to see the rest. Before, `terms` was required and agents got "No matches." when they tried `*`.

### Changed
- `haya find` behaves as before. Its answer code moved into `Haya.Core` (`QueryAnswer`), so `haya mcp` shares it with the CLI.
- `haya --help` groups the commands under Explore, Generate and Other, and help and errors are coloured on a terminal (Flap 0.0.2). `--no-color` (now a global flag), `NO_COLOR`, `TERM=dumb` and pipes turn the colour off.
- **Breaking:** the graph format renames a component's `dependsOn` to `uses` (graph `0.6`, describe `0.7`; `usedBy` is unchanged), so
  the explorer, the graph JSON and the coming query commands share one vocabulary. Describe `0.7` changes no key (describe `0.0`
  to `0.6` still read); the explorer panel section is now called **Uses**. Backstage and Datadog `dependsOn` are those
  catalogs' own keys and are unchanged. See ADR022.
- The CLI parser is now Flap (was Argu), see ADR021. Commands, flags and output are unchanged. `haya <command> --help` now
  exits 0, the input path can appear anywhere on the line, and help and error text follow Flap's layout. Subcommands are listed in
  the order crc, describe, diagram, backstage, datadog, config.

## [0.1.0] - 2026-11-12

### Added
- Configuration: defaults for output path, formats, detail, `crc` diagrams, referenced assemblies (`dotnet.references`) and the
  explorer's detail and complexity colours (`viewer`) can be set in `.haya/config.json`, a global `haya/config.json` in the OS
  config directory, or `HAYA_*` environment variables. Flags still win. `haya config list | get | set | unset` reads and writes
  it on both CLIs. The graph's optional `viewer` object carries the explorer settings. Output directories are created when
  missing. See ADR020 and the [configuration reference](docs/reference/configuration.md).
- The html explorer's filters are hidden until the **Filters** button is pressed.
- The html explorer's side panel can be hidden and shown again with the **Panel** button or `p`. It is open by default on a
  wide screen (the choice is remembered) and covers the whole graph on a phone, opened only with the Panel button, sliding in from the right.
- The html explorer's address now always holds a link to the current view: shown apps, apps opened to their classes, and the
  selected node or line (`#open=…&show=…&classes=…&select=…&edge=…`). Opening such a link, or editing the hash, restores the
  view. Existing `#open=` and `#select=` links still work. See ADR019.

### Changed
- `haya --help` groups the commands under Explore, Generate and Other, and help and errors are coloured on a terminal (Flap 0.0.2). `--no-color` (now a global flag), `NO_COLOR`, `TERM=dumb` and pipes turn the colour off.
- **Breaking:** `--detail members` records **dependencies** between annotated classes instead of `Uses`. When an annotated
  class reaches another annotated class of its app in code, directly or through any number of classes and interfaces without
  a Haya attribute, that is a dependency, with the unannotated types in between (`via`). The walk stops at the first annotated
  class; using an interface or abstract class also reaches its implementations in the source; framework, package and
  referenced-assembly types are never walked. Best effort: DI registrations, reflection, messaging and TypeScript free
  functions are not followed. Describe format `0.6` adds an optional per-component `dependencies: [{ name, source, via }]`
  (`0.0` to `0.5` still read). Graph format `0.5` replaces `uses` with `dependsOn: [{ id, via }]` and `usedBy`. The explorer's
  class panel shows **Depends on** and **Used by**, and an opened app draws a thin dashed line per dependency between its
  classes. `diagram --detail members -f mermaid` adds a `uses` relationship per dependency. `--verbose` (.NET) prints the size
  of the type graph and the time it took. Default output differs only in the describe and graph version strings. See ADR018.
- `haya describe` writes describe format `0.5`: every document has a top-level `"detail"` (`"apps"` by default), so default
  output differs from before in the version and that one line. Files from `0.0` to `0.4` are still read. The graph in
  `haya diagram -f html` is format `0.4`; the default page differs in that version string and the viewer code only. See ADR017.
- **Breaking:** `haya diagram -t/--diagram-type c4system|c4container` is replaced by `-d/--detail systems|apps|components`
  (default `systems`), in both CLIs. `--detail` picks the Mermaid level (systems, apps inside systems, classes inside apps),
  and for `-f html` whether the explorer has the classes in it: they are only there with `--detail components`. See ADR016.

### Added
- A `members` detail level, opt-in: `haya describe --detail members` and `haya diagram --detail members` record, for each class
  with a `[Responsibility]` or `[Collaborator]`, its public constructors (parameters in order) and the public methods,
  properties, fields and events declared on it, with types as the language writes them (`Task<bool>`, `Promise<boolean>`).
  Compiler-generated, inherited, non-public and `Object` override members are left out. Describe gains an optional per-app
  `components` array; `describe --detail apps|components|members` (default `apps`; `components` is the same as `apps` today).
  `crc`, `backstage` and `datadog` ignore it. See ADR017.
- With `--detail members`, the explorer's class panel shows **Constructor** and **Members** (graph format `0.4` adds
  `constructors` and `members` to a component). The exact-match **Uses** that came with them is replaced by dependencies
  (see Changed, ADR018).
- The org-explorer example (and its [live page](https://dburriss.github.io/haya-net/)) is built with `--detail members`: the
  Ordering, Billing and Catalog describe files now hold their classes' constructors and members. Its apps are all C# or
  TypeScript now (sources, `tech` and `language`), the languages Haya analyses; Go, Java, Kotlin and Python are gone.
- With `--detail components`, the explorer (`haya diagram -f html`) lists an app's components in its panel: each class that carries a `[Responsibility]`
  or `[Collaborator]` (`@Responsibility`/`@Collaborator` in TypeScript), once, with its source file. Graph format `0.3` adds
  the optional `components` field to app nodes. Other outputs are unchanged. See ADR014.
- `haya diagram --detail components` writes a Mermaid C4 component diagram (level 3): each app's annotated classes inside its
  boundary, with the technology of their source file (`.cs` is C#, `.ts` is TypeScript) and their responsibilities, and a
  relationship from the class each collaborator is on. See [Generate diagrams](docs/how-to/generate-diagrams.md) and ADR015.
- In the explorer with `--detail components`, double-click an app with annotated classes to open it: its classes are drawn inside it, the apps it connects
  to are shown, and lines go to the classes they are written on. Click a class for its source, responsibilities and
  relationships. Graph format `0.3` gives each component an `id` and edges `fromComponents`/`toComponents`.

### Fixed
- In the explorer, selecting a class (or searching for one) no longer keeps its app's and system's own lines and neighbours
  lit; only the class and its lines stay focused, with the app and system boundaries still drawn around it.

## [0.0.6] - 2026-11-11

### Changed
- `haya --help` groups the commands under Explore, Generate and Other, and help and errors are coloured on a terminal (Flap 0.0.2). `--no-color` (now a global flag), `NO_COLOR`, `TERM=dumb` and pipes turn the colour off.
- **Breaking:** `Relationship.InternalUser` and `ExternalUser` are removed (C#, TypeScript and describe files). Use a
  collaborator with `Kind = AppKind.Person` and `Relationship.Internal` or `External`. A describe file that still uses them, or
  any unknown relationship, is now an error; before, it read as `ExternalUser`. See ADR013.
- Releases are tag-driven: pushing a `v*` tag publishes `Haya` and `Haya.Tool` to NuGet with
  Trusted Publishing (no API key), both at one version. Use `./publish.sh` to bump, tag and push. Previously every push to
  `main` tried to publish. `Haya.Core` and `Haya.Roslyn` are no longer packable; `Haya.Tool` bundles them.

### Added
- People: a collaborator with `Kind = AppKind.Person` (C#; `kind: AppKind.Person` in TypeScript) is a user rather than an
  application. It is named with `AppName`, has no system and no `Meta`, and is one node however many apps name it. The Mermaid
  system and container diagrams draw `Person` or `Person_Ext`, and the explorer draws a person node. Backstage and Datadog leave
  people out. Describe format `0.4` adds the optional collaborator `kind`; graph format `0.2` adds the `person` node kind.
  `0.3` and older describe files are still read. See [the reference](docs/reference/attributes.md#people) and ADR013.
- The interactive explorer is published to GitHub Pages at <https://dburriss.github.io/haya-net/>, built in CI from `examples/org-explorer` (nine systems, JSON and YAML describe files); no HTML is committed.
- `haya diagram -f html` writes an interactive graph explorer: one self-contained page (no network, works from a file)
  for systems too big for a Mermaid diagram. It starts with every system collapsed to a box with its app count; double-click
  opens a system into a boundary around its apps (or shows the apps an app connects to), and selecting a node mutes what has
  no relationship with it. There is one numbered line per pair of boxes with an arrowhead per direction, small nodes with
  glyphs for kind, tier and lifecycle, kind/tier/lifecycle buttons that double as the legend and fade what is switched
  off, search that reveals hidden apps, and a side panel with details, inbound and outbound relationships. Apps known only
  from a collaborator are marked undocumented. A Theme button switches between automatic, light and dark, and the borders of systems, and the lines between them, are coloured yellow to deep red once they get complex (a system by its apps plus relationships, 7 or more; a line by its relationships, 3 or more), so the heavy ones stand out. Both stacks emit identical pages. See
  [the how-to](docs/how-to/explore-the-system-graph.md), the [graph format](docs/reference/graph-format.md) and ADR011.
- `haya datadog` writes Datadog Software Catalog entities (`entity.datadog.yaml`, schema v3) on both the .NET tool and
  the Bun CLI: a `service`, `datastore` or `queue` per application with `dependsOn`, a `system` per system, and stubs for
  collaborators that are not in the catalog. Checked against Datadog's JSON Schemas in the tests. See
  [the how-to](docs/how-to/publish-to-datadog.md) and ADR010.
- `Lifecycle` and `Tier` on `Meta` (C# attributes and TypeScript `meta()`), written to the Datadog entity.
- Describe format `0.3`: optional `meta.lifecycle`, `meta.tier` and an app-level `language` (`dotnet` or `javascript`)
  stamped by the analyser. `0.2` and older files are still read.
- `--include-references` and `--include-assembly <glob>` (with `--verbose`) read Haya attributes from public types in
  referenced packages/DLLs (C# only). Off by default. See
  [the how-to](docs/how-to/include-referenced-packages.md) and ADR009.
- Custom TypeScript annotations with defaults: `defineResponsibility`, `defineCollaborator` and `defineMeta` in
  `@haya/annotations` declare an annotation with options baked in; options at the usage site override them. See
  [the tutorial](docs/tutorials/custom-attributes-typescript.md) and ADR008.
- Custom C# attributes with defaults: derive from `ResponsibilityAttribute`, `CollaboratorAttribute` or `MetaAttribute` and
  put `ResponsibilityDefaults`, `CollaboratorDefaults` or `MetaDefaults` on the class to bake in values; values at the
  usage site override them. Works for attributes in source and in compiled assemblies. See
  [the tutorial](docs/tutorials/custom-attributes-csharp.md) and ADR008. (Previously, subclasses were silently ignored.)
- Documentation reorganised by Diataxis under `docs/` (tutorials, how-to guides, reference, explanation), a new README
  with logo and badges, and an ADR index. `Attributes.md` moved to `docs/reference/attributes.md`.
- C4 Level 2 (container) diagram: `crc -cc` adds it after the level 1 diagram and `diagram -t c4container` writes only
  it, in both `Haya.Tool` and `Haya.Bun`. Each app is drawn inside the boundary of its system; other systems are
  drawn as systems, and collaborator `Technology`/`Protocol` label the relationships. See ADR007.
- `Technology` and `Kind` on `Meta` (`meta({ technology, kind })` in TypeScript). `Kind` is an `AppKind`
  (`Service`, `WebApp`, `Api`, `Worker`, `Database`, `Queue`) and picks the shape of the app in the level 2 diagram.
- Every command accepts several inputs (solutions, tsconfig projects and/or describe files, mixed) and builds one
  system from them, in both `Haya.Tool` and `Haya.Bun`: `haya backstage a.json b.json ../other/Other.sln`.
  Apps with the same system and name are merged (conflicting meta fields produce a warning, first wins). `diagram`
  shows every system with the relationships between them, `backstage` links apps in the catalog instead of emitting
  stubs, and `crc` gets a section per app. Single-app output is unchanged. See ADR006.
- `crc`, `describe`, `diagram` and `backstage` accept a `haya describe` file (`.json`, `.yaml`, `.yml`) as input
  in both `Haya.Tool` and `Haya.Bun`, so a describe file can be generated once and rendered into other formats
  (or converted json/yaml) without re-analysing the code. Decoding lives in `Haya.Core` (`Decode.fs`).
- `Haya.Bun` is a working CLI: `crc`, `describe`, `diagram` and `backstage` for TypeScript projects, with a static analyser
  built on the TypeScript compiler API (ADR005). Output is identical to `Haya.Tool` for the examples (`bun run parity`).
- `src/Haya.TypeScript` (`@haya/annotations`): `@Responsibility`, `@Collaborator` and `meta()` for TypeScript, replacing
  the example's copied `haya.ts`.
- `examples/typescript/example`: TypeScript equivalent of the C# example; its `CRC.md` is now generated by the CLI.
- `src/Haya.Bun`: experimental Fable → TypeScript build of the CLI running on Bun (command skeleton).
- `AGENTS.md` (with `CLAUDE.md` symlink), `global.json`, `nuget.config`, local Fable tool manifest.

### Changed
- `haya --help` groups the commands under Explore, Generate and Other, and help and errors are coloured on a terminal (Flap 0.0.2). `--no-color` (now a global flag), `NO_COLOR`, `TERM=dumb` and pipes turn the colour off.
- The `describe` document is now version `0.2`: an app's `meta` may have `tech` and `kind` (left out when unset).
  Versions `0.0` and `0.1` are still read as input.
- The `describe` document moved to version `0.1` before `0.2`: `{ "apps": [ { meta, responsibilities, collaborators } ], "version": "0.1" }`
  (was a single app at the top level, version `0.0`). Version `0.0` files are still read as input.
- Library API: `Describe`, `Crc`, `Diagram` and `Backstage` take an `App list` instead of a `Descriptor list`;
  command records have `InputPaths: string list` instead of `PathToSln`.
- `Haya.Bun` references `Haya.Core` as a whole and compiles all of it with Fable (previously three linked files).
- `crc` markdown is rendered by an internal builder instead of FuncyDown (output unchanged, always LF line endings).
- JSON/YAML output is written with Flexi.Json and Flexi.Yaml via explicit encoders (ADR004), replacing
  System.Text.Json and YamlDotNet. JSON is unchanged. YAML is equivalent but laid out differently: sequences are
  indented under their key, sequence items that are mappings start on a new line, and `version` is now the
  string `'0.0'` (previously it parsed as a float).
- Roslyn analysis moved out of `Haya.Core` into the new `Haya.Roslyn` project (ADR003). `Haya.Core` no longer
  references Roslyn or `Haya`; `Direction`/`Relationship` now also live in `Haya.Core.Analysis`. CLI output is unchanged.
- Target .NET 10 (`Haya` attributes stay on netstandard2.0).
- Upgraded dependencies: Roslyn 5.9, YamlDotNet 18.1, FuncyDown 1.4.2, Argu 6.2.5.
- Tests migrated to xunit.v3 on Microsoft.Testing.Platform.
- CI uses the SDK from `global.json` and builds the Bun project.

### Fixed
- Markdown table cells escape `|` and newlines.
- `diagram` (and the `crc` C4 diagram) apply the same default system for a collaborator without a `System` as
  `backstage`: the owning app's system, or `External` for external relationships.
- `backstage`: an app now lists, in `dependsOn`, the apps in the catalog that declare it as an upstream collaborator.
- `backstage`: a collaborator without a `System` now takes its owning app's system (or `External` when its
  relationship is external) instead of producing a component named `-name` with an empty domain.
- `backstage`: `dependsOn` and `dependencyOf` now follow the collaborator `Direction`: downstream collaborators go in
  `dependsOn`, upstream ones (they call this app) in `dependencyOf`, together with the apps in the catalog that call
  it. Before, every collaborator was in `dependsOn` and, with a wrong name, in `dependencyOf`. Single-app output changes.
- `backstage` no longer fails for an app without `meta()`; it catalogues the collaborators only (regression test added).
- `backstage -f json` now writes JSON (an array of Component entities) instead of YAML, on both stacks.
- `Haya.Bun` now finds annotations in workspace packages imported by name (symlinked into `node_modules`) and in
  projects listed under tsconfig `references`; both were silently skipped before.
- `Haya.Tool` no longer emits a responsibility twice and drops the collaborator for a C# class that has both
  `[Responsibility]` and `[Collaborator]`; both are now emitted once, matching `Haya.Bun`.
- Solutions containing F# projects no longer crash analysis; only C# projects are analysed.

### Removed
- FSharpPlus dependency.
- Direct `Microsoft.Build` package references (Roslyn's MSBuild build host handles project loading).

## [0.0.4] - 2024-09-27

### Added
- `Technology` field to the `CollaboratorAttribute` attribute.
- `describe` command to the `Haya.Tool` for outputting json or yaml description.
- `diagram` command for outputting diagrams with mermaid support.
- `backstage` command for outputting a backstage catalog spec.
- `version` field for the internal spec.
- YAML support as an output format.
- `Owner` on CollaboratorAttribute.
- `diagram` command for outputting diagrams. Currently only mermaid support.

### Changed
- `haya --help` groups the commands under Explore, Generate and Other, and help and errors are coloured on a terminal (Flap 0.0.2). `--no-color` (now a global flag), `NO_COLOR`, `TERM=dumb` and pipes turn the colour off.
- Json output of `componentSource` is now relative to the executing directory.
- Added `protocol` field to the Descriptor, used in json output.
- `Team` to `Owner` on MetaAttribute.

### Removed

- json format for the crc command.

## [0.0.3] - 2024-09-21

### Added

- DocComments on the Attributes
- Added this changelog

### Changed
- `haya --help` groups the commands under Explore, Generate and Other, and help and errors are coloured on a terminal (Flap 0.0.2). `--no-color` (now a global flag), `NO_COLOR`, `TERM=dumb` and pipes turn the colour off.
- Attributes are now published independently in the `Haya` package

### Removed

## [0.0.2] - 2024-09-20

### Added

- Added documentation page for the attributes.

## Changed

- Changes `Tech` field to `Protocol` field on the `CollaboratorAttribute` attribute.

## [0.0.1] - 2024-09-16

Initial release of the project.

### Added

- Added the `MetaAttribute` attribute.
- Added the `ResponsibilityAttribute` attribute.
- Added the `CollaboratorAttribute` attribute.
- Added the `Haya` dotnet tool with the `crc` command.

### Fixed

### Changed
- `haya --help` groups the commands under Explore, Generate and Other, and help and errors are coloured on a terminal (Flap 0.0.2). `--no-color` (now a global flag), `NO_COLOR`, `TERM=dumb` and pipes turn the colour off.
### Removed
