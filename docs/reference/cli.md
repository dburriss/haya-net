# CLI reference

Two CLIs share the same commands, flags and output:

| Tool | For | Run as |
| --- | --- | --- |
| `Haya.Tool` | C# solutions | `haya` (.NET tool) |
| `Haya.Bun` | TypeScript projects | `bun run src/Haya.Bun/haya.ts` or the compiled `dist/haya` |

```
haya <command> [options] <inputPath...>
```

**Inputs** (always last): one or more of a solution (`Haya.Tool`), a `tsconfig.json` or folder containing one
(`Haya.Bun`), or a [describe file](describe-format.md) (`.json`, `.yaml`, `.yml`) for either tool. Inputs are merged
into one system. `haya --help` and `haya <command> --help` list the options.

Defaults for most flags can be set in [configuration](configuration.md) (`haya config`); a flag on the command line always wins, and
`haya config` itself is a command of both CLIs. The defaults listed below are the built-in ones.

Exit code is `0` on success and `1` on error. Warnings go to stderr.

**Progress.** Commands that analyse code (`crc`, `describe`, `diagram`, `backstage`, `datadog`, `likec4`, `cache build`, the first-load or `--refresh` build of the explore verbs, `site generate`, and the initial build of `site serve`) show a spinner with a short phase label (`Opening X`, `Analysing X`) on **stderr**, replaced by a `✔` or `✘` line when done. It appears only when stderr is a terminal; stdout is unchanged. Off a terminal (a pipe, a redirect, `TERM=dumb`) nothing animates, no control sequences are written, and the output is exactly as before: the two lines `Building cache for X ...` and `Cached N entities in S s` where they were already printed, and nothing extra for the render commands and `cache build`. `NO_COLOR` removes the colour only; the spinner still animates. `--no-color` (a .NET CLI flag; the Bun CLI has none) also removes the spinner's colour, and the spinner still animates. Ctrl-C restores the cursor. No spinner for answers from an existing cache, `config`, help, completions, the `mcp` server, or the `site serve` rebuild-on-request. See [ADR035](../adr/ADR035-spinner-on-stderr.md).

`haya completions <shell>` (`Haya.Tool` only) prints a shell completion script; see [Enable shell completion](../how-to/enable-shell-completion.md).

## Referenced assemblies (`Haya.Tool` only)

All four commands accept these flags. By default only the C# source in the solution is analysed.

| Flag | Meaning |
| --- | --- |
| `--include-references` | Also read public types in referenced packages/DLLs that reference Haya |
| `--include-assembly <glob>` | Also read referenced assemblies whose name matches the glob (`*`, `?`). Repeatable; on its own it limits the scan to matching assemblies |
| `-v`, `--verbose` | Print each `Including <assembly>: <type>` that was picked up, and at `--detail members` the size of the type graph and the time spent on dependencies (`Dependencies: <n> types, <m> edges in <t> ms`) |

See [Include attributes from referenced packages](../how-to/include-referenced-packages.md). `Haya.Bun` has no equivalent.

## `crc`

Components, Responsibilities and Collaborators as Markdown, plus a "Noteworthy components" table for an app that has classes with `Important`.

| Flag | Meaning | Default |
| --- | --- | --- |
| `-o`, `--output-path` | Output file | `./CRC.md` |
| `-c`, `--c4` | Embed C4 level 1. Repeat (`-cc`) to also embed level 2 | off |

## `describe`

A [describe file](describe-format.md) of the analysed code.

| Flag | Meaning | Default |
| --- | --- | --- |
| `-o`, `--output-path` | Output file | `./haya.json` or `./haya.yaml` |
| `-f`, `--format` | `json` or `yaml` | `json` |
| `-d`, `--detail` | `apps` (responsibilities, important classes, collaborators and the app), `components` (the same as `apps` today: the classes are already named on each responsibility, important class and collaborator) or `members` (adds each annotated class's constructors, public members and dependencies, see [ADR017](../adr/ADR017-member-detail.md) and [ADR018](../adr/ADR018-component-dependencies.md)). Written to the file as `detail` | `apps` |
| `--metrics` | Measure the size and complexity of the code: lines, cyclomatic and cognitive complexity of each app over all its types, and with `--detail members` of each annotated class. Written as `metrics` (see the [describe format](describe-format.md) and [ADR038](../adr/ADR038-code-metrics.md)). Without it nothing is measured and the output is as before. Always on for `diagram -f html` and the cache, which the explore commands, the MCP server and the site read | off |

## `diagram`

| Flag | Meaning | Default |
| --- | --- | --- |
| `-o`, `--output-path` | Output file | `./c4-system-context.mermaid`, or `./diagram.html` for `-f html` |
| `-d`, `--detail` | `systems` (systems and how they connect), `apps` (the apps inside their systems), `components` (the classes inside the apps: those with a responsibility, `Important` or collaborator) or `members` (also each class's constructors, public members and dependencies). With `-f html`, `components` adds the classes to the explorer and `members` their constructors, members and dependencies; `systems` and `apps` give the same page. The dashed lines between classes are drawn only from `members`: `components` shows the classes without them. In the Mermaid diagram, `members` also draws a `uses` relationship for each dependency between two classes of an app | `systems` |
| `-f`, `--diagram-format` | `mermaid`, or `html` (an interactive explorer, one self-contained page) | `mermaid` |

## `backstage`

| Flag | Meaning | Default |
| --- | --- | --- |
| `-o`, `--output-path` | Output file | `./backstage.yaml` or `./backstage.json` |
| `-f`, `--format` | `json` or `yaml` | `yaml` |

## `datadog`

| Flag | Meaning | Default |
| --- | --- | --- |
| `-o`, `--output-path` | Output file | `./entity.datadog.yaml` or `./entity.datadog.json` |
| `-f`, `--format` | `json` or `yaml` | `yaml` |

Datadog only discovers a file named `entity.datadog.yaml` (or `service.datadog.yaml`) in your repository. The JSON
output, an array of entities, is for the Datadog Catalog API.

## `likec4`

Exports the systems, apps, users and relationships as a [LikeC4](https://likec4.dev/dsl/specification/) model (`.c4`). Classes and members are not exported. Decisions: [ADR040](../adr/ADR040-likec4-export.md), [ADR046](../adr/ADR046-likec4-capability-sequences.md).

| Flag | Meaning | Default |
| --- | --- | --- |
| `-o`, `--output-path` | Output file, or with `--layout split` the output folder | `./model.c4`, or `./likec4` with `--layout split` |
| `--layout` | `single` (one file) or `split` (`specification.c4`, `model.c4` and `views.c4` in a folder) | `single` |
| `--system <name>` | Only this system, its apps and the elements directly connected to them by an edge (each inside its own system, without that system's other apps). Matches the system name or id, ignoring case; an unknown name is an error that lists the known systems | all systems |

The file has a `specification` (only the element kinds, tags and relationship kinds in use), a `model` and `views` (`index`, plus `<system>_view` for each system, then a `capability_<slug>` sequence view per capability that has calls). A capability view lists the steps of its flow between apps, systems and users, each titled `Label · Responsibilities` (events end ` (event)`), up to 6 app hops as on the site; a capability with no steps has none, and with `--system` only those whose participants all remain. The command always analyses at members detail (slower than apps detail); there is no flag for it. Output is the same from the C# and the TypeScript tool.

## `site generate`

Writes a static site (html and json beside each page) of owners, systems and apps, with the explorer, from the cache. Like the explore
commands it takes no positional inputs, and it builds the cache on the first run when there is none. Decision: [ADR033](../adr/ADR033-site-generation.md).

| Flag | Meaning | Default |
| --- | --- | --- |
| `-o`, `--output-path` | Output folder | `site.output` in config, else `output.path` plus `site`, else `./site` |
| `--cache <dir>` | Cache directory | `.haya/cache`, or `cache.path` in config |
| `--input <path>` | Solution (`Haya.Tool`), `tsconfig.json` (`Haya.Bun`) or describe file to build the cache from when there is none. Repeatable | `cache.inputs` in config, then the single `*.sln` (or `tsconfig.json`) in the current directory |
| `--refresh` | Rebuild the cache from its inputs first | off |

Notes (building, staleness) go to stderr; stdout gets one line with the file count and folder.

## `site serve`

Serves the same site over http from memory (nothing is written to disk), as html for browsers and json for tools. Like `site generate`
it takes no positional inputs and builds the cache on the first run when there is none. Content negotiation and responses are in the
[site reference](site.md#content-negotiation); decision: [ADR034](../adr/ADR034-site-serve.md).

| Flag | Meaning | Default |
| --- | --- | --- |
| `--port <port>` | Port to listen on, 1 to 65535 | `8080` |
| `--host <host>` | Address to listen on | `127.0.0.1` (localhost only) |
| `--cors` | Send `Access-Control-Allow-Origin: *` and answer preflight requests | off |
| `--cache <dir>` | Cache directory | `.haya/cache`, or `cache.path` in config |
| `--input <path>` | Solution (`Haya.Tool`), `tsconfig.json` (`Haya.Bun`) or describe file to build the cache from when there is none. Repeatable | `cache.inputs` in config, then the single `*.sln` (or `tsconfig.json`) in the current directory |
| `--refresh` | Rebuild the cache from its inputs before serving | off |

Stdout gets one line, `Serving site at http://127.0.0.1:8080/ (Ctrl-C to stop)`, once the server is listening. Notes (building,
staleness) and rebuild logs go to stderr. While running, the site rebuilds itself when the sources change.

| Exit code | Meaning |
| --- | --- |
| `0` | Stopped cleanly (Ctrl-C) |
| `1` | Usage error, unreadable input, or the port is in use |

## `mcp` (`Haya.Tool` only)

Serves the query tools (`find`, `show`, `relations`, `impact`) to coding agents over stdio, using the Model Context Protocol. It
reads the cache, builds it on the first question when there is none, and takes no positional inputs. The tools are in the
[MCP tools reference](mcp-tools.md); registering it is in [Use Haya with an AI coding agent](../how-to/use-haya-with-an-ai-agent.md).

| Flag | Meaning | Default |
| --- | --- | --- |
| `--cache <dir>` | Cache directory | `.haya/cache`, or `cache.path` in config |
| `--input <path>` | Solution or describe file to build the cache from when there is none. Repeatable | `cache.inputs` in config, then the single `*.sln` in the current directory |
| `--refresh` | Rebuild the cache from its inputs at the first question | off |

How-to guides: [diagrams](../how-to/generate-diagrams.md), [Backstage](../how-to/publish-to-backstage.md),
[Datadog](../how-to/publish-to-datadog.md), [LikeC4](../how-to/export-to-likec4.md),
[several systems](../how-to/document-multiple-systems.md), [CI](../how-to/run-in-ci.md).
