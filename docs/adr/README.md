# Architecture decision records

Why Haya is built the way it is. Each record is one decision; newer records can supersede parts of older ones.

| ADR | Decision | Notes |
| --- | --- | --- |
| [ADR001](ADR001-separate-commands-per-format.md) | Separate commands per output format | |
| [ADR002](ADR002-bun-typescript-runtime.md) | Bun and TypeScript runtime for the TypeScript tool | |
| [ADR003](ADR003-split-roslyn-from-core.md) | Split Roslyn analysis from `Haya.Core` | |
| [ADR004](ADR004-fable-compatible-core-libraries.md) | Fable-compatible libraries in the core | |
| [ADR005](ADR005-typescript-annotations-and-analyser.md) | TypeScript annotations and static analyser | |
| [ADR006](ADR006-multi-app-system-model.md) | Multi-app system model, describe format 0.1 | Describe format superseded by 0.2 in ADR007 |
| [ADR007](ADR007-container-diagram-and-app-kind.md) | C4 container diagram and `AppKind`, describe format 0.2 | Describe format superseded by 0.3 in ADR010 |
| [ADR008](ADR008-custom-attribute-defaults.md) | Defaults for custom attributes and annotations | |
| [ADR009](ADR009-referenced-assembly-analysis.md) | Opt-in analysis of referenced assemblies (C#) | |
| [ADR010](ADR010-datadog-command-and-language.md) | Datadog command, analyser-stamped language, lifecycle and tier, describe format 0.3 | Describe format superseded by 0.4 in ADR013 |
| [ADR011](ADR011-interactive-html-explorer.md) | Interactive html graph explorer (`diagram -f html`) | Component sources added to the graph in ADR014 |
| [ADR012](ADR012-complexity-colours-in-the-explorer.md) | Complexity colours in the explorer: a ramp from a cutoff, by apps + relationships | |
| [ADR013](ADR013-person-collaborators.md) | Person collaborators: a `Kind` on `Collaborator`, `InternalUser`/`ExternalUser` removed, describe format 0.4 | Describe format superseded by 0.5 in ADR017 |
| [ADR014](ADR014-components-in-the-explorer-panel.md) | Components (classes and their source) listed in the explorer panel, graph format 0.3 | Component diagram added in ADR015; opt-in with `--detail components` in ADR016 |
| [ADR015](ADR015-component-diagram.md) | C4 component diagram (`diagram -t c4component`) and opening apps into their classes in the explorer | `-t` replaced by `--detail` in ADR016 |
| [ADR016](ADR016-diagram-detail.md) | One `--detail systems\|apps\|components` level for diagrams; classes in the explorer opt-in | Extended with `members` in ADR017 |
| [ADR017](ADR017-member-detail.md) | A `members` detail level: constructors, public members and `Uses` per class, describe format 0.5, graph format 0.4 | `Uses` replaced by dependencies in ADR018 |
| [ADR018](ADR018-component-dependencies.md) | Dependencies between annotated classes, walked through unannotated types, under `members`; describe format 0.6, graph format 0.5 | |
| [ADR019](ADR019-viewer-deep-links.md) | The explorer keeps its view in the address hash: shown apps, opened apps, selection | |
| [ADR020](ADR020-layered-config.md) | Layered configuration: env vars, local and global `config.json`, sectioned keys, `haya config` | |
| [ADR021](ADR021-flap-cli-parser.md) | Flap replaces Argu as the CLI parser; command tree in `Haya.Cli`; usage errors exit 1 | Bun still on yargs |
| [ADR022](ADR022-graph-uses-key.md) | The graph's `dependsOn` is renamed `uses`; graph format 0.6, describe format 0.7 | Supersedes the key name in ADR018 |
| [ADR023](ADR023-agent-query-index.md) | A persisted index for coding agents: `haya index`, with `find`, `neighbours`, `get` and `impact` queries to follow, .NET only | Experimental |
| [ADR024](ADR024-query-cli-grammar.md) | Noun-verb query CLI: `system\|app\|owner\|type ls\|show\|uses\|used-by\|impact`, `find`, name resolution, formats, exit codes | Replaces the PoC `haya query` (ADR023); Bun has no query verbs yet |
| [ADR025](ADR025-cache-command.md) | `haya index` becomes `haya cache build`, with a new `cache clear`; `--index`, `index.path`, `index.inputs` and `.haya/index` become `--cache`, `cache.path`, `cache.inputs` and `.haya/cache` | Renames ADR023/ADR024 vocabulary |
| [ADR026](ADR026-mcp-server.md) | `haya mcp`: the four query tools over stdio (Model Context Protocol), C# only, with a cache loaded on demand | Serves the ADR024 queries; the eval comparison decides its success |
| [ADR027](ADR027-app-and-user-attributes.md) | `App` replaces `Meta` and can be declared several times per solution; `User` is a collaborator preset with `Person`, `Agent` and `MobileApp` kinds; `Name` replaces `AppName`; describe format 0.8, graph format 0.7 | `App`, `Name` and several apps are implemented; `User` and the new kinds are not yet. Changes the vocabulary of ADR006 and ADR007 |
| [ADR028](ADR028-important-attribute.md) | `Important` marks a class worth surfacing without a CRC card: a component in the explorer, the component diagram and the cache, a "Noteworthy components" table in the CRC, not in Backstage or Datadog; describe format 0.9, graph format 0.8, cache index 0.3 | Builds on ADR014, ADR015, ADR016 and ADR027 |
| [ADR029](ADR029-tags.md) | `Tags` on `App`, `Responsibility`, `Important`, `Collaborator` and `User`: normalised labels on a class or an app, searchable in the explorer (`#tag`, clickable chips), `--tag` on the explore commands, `metadata.tags` in Backstage and Datadog; describe 0.10, graph 0.9 | Builds on ADR014, ADR024, ADR027 and ADR028 |
| [ADR030](ADR030-collaborator-interaction.md) | `Interaction = Publishes \| Consumes` on `Collaborator` replaces the data description heuristic and the `Queue` requirement of `impact --through-events`; a consumer and a publisher are both stored as using the broker; describe 0.11, graph 0.10, cache index 0.4 | Builds on ADR023, ADR024 and ADR027; replaces the "No publish or consume direction" consequence of ADR023 |
| [ADR031](ADR031-connection-counts.md) | App rows of `ls` and `find` (and the MCP `find`) carry `uses`, `used-by` and `users` counts equal to what `app uses` and `app used-by` list; `--unused` and `--no-uses` filters; no cache change | Builds on ADR023, ADR024 and ADR030 |
| [ADR032](ADR032-bulk-edge-listing.md) | `app ls --edges` and MCP `find edges=true` add the names each app uses to its row, from the same walk as `app uses`; compact ` -> A, B` tail, JSON `usesNames`; apps only; no cache change | Builds on ADR031, ADR023, ADR024 and ADR030 |
| [ADR033](ADR033-site-generation.md) | `haya site generate` writes a static site (owners, systems, apps, explorer) from the index; pages are data with html and json renderers and one `negotiate` for a later `site serve` | Builds on ADR011, ADR019, ADR023 and ADR024 |
| [ADR034](ADR034-site-serve.md) | `haya site serve` serves the site from memory through the shared `Serve.respond` (`HttpListener` on .NET, `Bun.serve` on Bun); a per-request throttled staleness check with a single-flight rebuild instead of a file watcher; localhost by default; opt-in `--cors`; GET and HEAD only | Builds on ADR033 |
| [ADR035](ADR035-spinner-on-stderr.md) | Slow commands show a spinner on stderr only on a terminal, plain lines otherwise; the Bun analyser runs in a Worker so the event loop can tick and Ctrl-C can restore the cursor | Builds on ADR033 and ADR034 |
| [ADR036](ADR036-status-in-core-flap-console-in-tool.md) | `Flap.Console` only in `Haya.Tool`; a pure `Status` module in `Haya.Core` mirrors Flap's terminal bytes for the Bun CLI, pinned by shared golden tests | Builds on ADR004 and ADR021 |
| [ADR037](ADR037-repository-base-url.md) | `repository.baseUrl` (default `https://github.com`) and `repository.default` config; the default fills apps with no `Repository`, and a slug is expanded to a full URL when the descriptors are built, so describe files are self-contained and renders need no config | Builds on ADR020 and ADR033 |
| [ADR038](ADR038-code-metrics.md) | `Loc`, `Lloc`, `Cc` and `CogC` per annotated class and per app (raw values from the analysers, arithmetic in Core, averages derived from sums); a `Metrics` switch, on for `describe --metrics`, html diagram, cache and site; types of multi-app projects attributed by reachability | Builds on ADR018, ADR023, ADR024 and ADR027 |
| [ADR039](ADR039-describe-carries-system-metrics.md) | A describe file keeps each app's `own` totals, the shared-project types it counts and the unplaced ones (describe 0.14, optional `shared`); system totals and `Unplaced` are computed from the described apps (`Totals.ofApps`), so a site or cache built only from describe files shows what a source build shows; merge joins shared types by `(source, name)`; index 0.6 | Builds on ADR038, ADR023, ADR027 and ADR033 |
| [ADR040](ADR040-likec4-export.md) | A separate `likec4` command writes the graph (systems, apps, users, edges; not classes) as LikeC4 DSL, one file or split into specification, model and views; `--system` keeps a system, its apps and their direct neighbours | Builds on ADR001 and ADR039 |
