# ADR047: Language analysers are Flap plugins that emit a describe file

Date: 2026-12-17  
Status: Proposed  
Author: dburriss  
Builds on: [ADR002](ADR002-bun-typescript-runtime.md) (Bun), [ADR003](ADR003-split-roslyn-from-core.md) (Roslyn split from Core), [ADR018](ADR018-component-dependencies.md) (type graph), [ADR023](ADR023-agent-query-index.md) (index), [ADR038](ADR038-code-metrics.md) (metrics)

### Context
Haya has two CLIs for one product. `Haya.Tool` (.NET, Flap) analyses C# with Roslyn; `Haya.Bun` (yargs) analyses TypeScript. Both share `Haya.Core` (compiled with Fable into the Bun CLI), but each declares its own commands, flags and help text, and `bun run parity` exists to keep them equal. `Haya.Tool` also carries Roslyn and MSBuild, which rules out a small or Native AOT binary. Adding a language means a third CLI.

Flap (0.2) has a plugin model: `haya foo` runs an executable `haya-foo`, discovered in a managed folder, described through a hidden `--flap-describe` flag, installable with `haya plugin install`. See Flap's `docs/explanation/plugins.md`.

Flap's model gives a plugin a whole command tree. That is the wrong seam here: `crc`, `diagram`, `backstage`, `datadog`, `likec4`, `site`, `mcp` and the explore verbs are language-neutral and live in `Haya.Core`. Only *finding the attributes in source* is language-specific.

### Decision
**Every language is a plugin. `haya` bundles no analyser.** `haya-dotnet` (Roslyn) and `haya-ts` (TypeScript compiler API) are separate executables; `haya` is one language-neutral host that owns the command tree, config, rendering, cache, index, `site` and `mcp`.

- **The seam is the analyse call.** `haya-<lang> analyse <input> [options]` analyses one input and returns a describe document. The host picks the plugin from the input (`.sln`, `.csproj` → `dotnet`; `tsconfig.json`, a directory with one → `ts`; a describe file needs none) and `--language` overrides it. The plugin declares what it accepts in its describe envelope.
- **Describe is the encoded analysis.** This is the rule the rest hangs on: a describe file is the complete, serialised result of a scan. Detail levels (`--detail`, `--metrics`, `--type-graph`) only decide which sections are *present*, never what the format can express. Anything an analyser can capture in a scan MUST have a place in describe, so that a describe file is always enough to produce what the source would, for every command (`crc`, `diagram`, `backstage`, `datadog`, `likec4`, the explore verbs, `site`, `mcp`). A fact the scan sees but describe cannot hold is a bug in the format, not a reason to keep the source around.
  - **Gap today** (checked on `examples/dotnet/Example.sln`, see Context): the type graph (unannotated types, their edges, namespace-qualified names, `file:line`) is captured by the scan and absent from describe. Describe gains an optional `typeGraphs` section (0.17), the `Index.TypeGraph` shape the index already persists. Reading older files is unchanged: an absent section means "not captured", as `metrics` does.
  - **Audit as part of the work.** Before the format is frozen, list everything `Roslyn.fs`/`Descriptors.fs` and the TypeScript analyser capture (projects and which app they belong to, diagnostics, referenced assemblies, test-project flags, language, the raw components that `Partition` reads) and give each a place in describe or record why it is derived. The unit test for this is the one run above, automated: analyse an example to a describe file, build the cache and site from the file and from the source, and require identical output (`bun run parity` extends to it).
  - **The cache is describe.** `index.json` already holds `describe` plus `typeGraphs`; with the type graph in describe it holds describe plus bookkeeping (search mode, created-at, inputs), and `haya cache build <file>` and `haya cache build <source>` give the same index.
  - **The plugin protocol is describe.** `haya-<lang> analyse` returns a describe document, nothing else. There is no second plugin-only format and no "raw projects and components" side channel: if `Partition` needs it, it is part of the analysis and goes in describe.
- **Attribution stays in Core, over describe.** `Partition`, `Merge`, `Index.attribute` and the dependency walk (`Dependencies.attach`) stay in `Haya.Core` and run in the host on what describe carries, so the rules exist once. Where a rule today needs something the analysers keep to themselves, that something moves into describe (the audit above), rather than the plugin running the rule.
- **Events on stdout, large results by file.** The plugin writes newline-delimited JSON events on stdout while it works: `phase` (the spinner label), `warn`, and a final `result` naming a file (`{"event":"result","file":"…"}`) or, for small results, carrying the data. Its stderr is inherited, so its own diagnostics reach the terminal untouched. Exit code 0 means a result was written. The host owns the spinner and prints warnings above it, as `Busy` does today.
- **The host runs the plugin itself**, using Flap's discovery (`Plugins.discoverWith`, `DiscoveredPlugin.Path`, the describe envelope, the index, `plugin install|list|upgrade|remove`) but not Flap's passthrough dispatch, because the host must read the plugin's output instead of handing it the terminal. `haya <lang> analyse` is also reachable as a passthrough for debugging.
- **Configuration is resolved by the host** (`Config.fs`, `Haya.Core`) and passed as arguments: references, assembly globs, repository and systems, `--members`, `--metrics`, `--type-graph`, `--verbose`. A plugin reads no Haya configuration of its own, except its own language settings (`dotnet.references.*`), which the host forwards as plain values.
- **Contract version.** The envelope carries `flapPlugin` (Flap's) and a Haya `analyseApi` integer; the host refuses a plugin outside the range it supports and says which to upgrade. `minHostApi` covers the other direction.
- **Distribution.** `haya-dotnet` is a NuGet tool (Flap's `nuget:` installer); `haya-ts` is a compiled Bun binary on GitHub releases (`gh:` installer). Neither is bundled. Running an analysing command with no plugin for the input says `no analyser for X: haya plugin install dotnet` (a well-known name table maps `dotnet`/`ts` to their sources).
- **`Haya.Bun`'s yargs CLI is removed.** `haya-ts` needs only `analyse`; compiling `Haya.Cli` with Fable is not needed for it. `Haya.Cli` and `Haya.Tool` become the host, with no Roslyn reference.
- **No warm server in the first version.** A long-lived `serve` mode is left as an extension (see below).

### Spike results (2026-12-17)
Throwaway spike in the session scratchpad, a Flap 0.2.1 host and a stub plugin (.NET, not AOT) on macOS arm64:

- Flap discovery and describe work with the host running the plugin itself: `discoverWith` found it in a named folder, read its envelope and version, and gave the path to start. Nothing needed changing in Flap.
- Events stream live: the first `phase` arrives after the process start (about 120 to 140 ms for a non-AOT .NET plugin), well before the result.
- Transport for the result: 1 MB inline 303 ms, via file 306 ms; 50 MB inline 572 ms, via file 418 ms (including about 130 ms start). A 50 MB result as one JSON line works but is the wrong default; a file avoids a single giant line and double buffering. A temp server (socket, HTTP) was not tried: stdout events plus a file do the job without ports, firewalls or discovery, and both ends are ours if that changes.
- Five cold spawns of the plugin took 725 ms, against 162 ms for five requests to one `serve` process fed through stdin: about 115 ms saved per request after the first. With the stub that is small; with `MSBuildWorkspace`, where opening a solution takes seconds, a warm server may matter for `site serve` and `mcp` refreshes. Not measured with Roslyn.
- Not tested: cancelling (Ctrl+C and SIGTERM) when the host owns the process rather than Flap's `Plugins.run`, which forwards SIGTERM itself; the host would copy that handler. Windows was not tried.

### Consequences
- *Pros:*
  - One CLI surface, one help text, one set of flags: `parity` becomes "both plugins produce the same describe file", a far smaller contract.
  - `haya` loses Roslyn and MSBuild; Native AOT becomes possible. A language is one executable and no host change.
  - The describe file becomes the only interchange, and complete: the explorer and site can be generated from describe files alone.
  - Plugins run out of process, so MSBuild's dependency conflicts and crashes no longer reach the host.
- *Cons:*
  - Three things to install and keep compatible. Needs the `analyseApi` handshake and good errors.
  - Progress, cancellation and large results move onto a protocol we own.
  - Describe files grow when the type graph is included (optional, off unless asked for).
  - Making describe complete is real work: the audit may find more than the type graph.
  - Tests that load `examples/dotnet/Example.sln` in-process go through the plugin, or call its library directly.
  - The first run needs a `plugin install`; `haya` with no plugin cannot analyse anything.

### Alternatives considered
- **Language as the command (`haya dotnet crc`).** Duplicates rendering and commands per plugin and breaks the CLI users have. Rejected.
- **In-process loading** (`AssemblyLoadContext`). Ruled out by AOT and it would tie plugins to .NET.
- **A long-lived server or JSON-RPC as the default.** More to build and get wrong, for a gain only measurable with a real Roslyn plugin. Kept as an extension: `haya-<lang> serve`, reading one request per line on stdin and answering with the same events.
- **Bundle `haya-dotnet` in the main tool.** Would keep Roslyn in the host and defeat the point.

### Left out
- Plugins for anything other than analysis (renderers, new commands); Flap's passthrough already allows them.
- Signing or sandboxing plugins; Flap's trust note applies (plugins run with the user's privileges).
