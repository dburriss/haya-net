# ADR035: Spinner on stderr; Bun analysis in a Worker

Date: 2026-12-10  
Status: Accepted  
Author: dburriss  
Builds on: [ADR033](ADR033-site-generation.md) and [ADR034](ADR034-site-serve.md) (the commands that build a cache or a site)

### Context
Analysing a solution or a `tsconfig.json` can take many seconds with no output, so the CLI looks hung. The progress has to stay off stdout (stdout is data),
must not change the output when piped, and must behave the same on the .NET tool and the Bun CLI. The Bun analyser is synchronous: one `ts.Program` build
blocks the event loop, so a timer on the main thread cannot tick.

### Options considered
- **A static line** ("Analysing ..."): works, but still looks hung on a large project.
- **Frames between steps:** the analyser has no checkpoints inside one `ts.Program` build, so frames would only move between inputs.
- **Spinner inside the Worker:** the animation would run, but SIGINT handlers cannot run on a blocked main thread, so Ctrl-C would leave the cursor hidden.
- **Analysis in a Worker, spinner on the main thread** (chosen).

### Decision
- Slow commands (`crc`, `describe`, `diagram`, `backstage`, `datadog`, `cache build`, the first-load or `--refresh` build of the explore verbs, `site generate`, the initial
  build of `site serve`) show a spinner and a phase label on **stderr**, ending in a `✔` or `✘` line. Only when stderr is a terminal and `TERM` is not `dumb`. Off a terminal:
  no animation, no control sequences, and exactly the lines printed before (`Building cache for X ...`, `Cached N entities in S s`; nothing extra for the render commands and `cache build`).
- `NO_COLOR` removes colour only; the spinner still animates. `--no-color` (a .NET CLI flag; the Bun CLI has none) also removes the spinner colour.
- Bun: the analyser runs in a Worker (`analyser/worker.ts`, wrapped by `analyseAllAsync`), one `Analysing <input>` phase per input. The main thread animates and handles Ctrl-C.
  The compiled binary embeds the worker as a second `bun build --compile` entry (`haya.ts analyser/worker.ts`) and resolves `/$bunfs/root/analyser/worker.ts`.
- Not shown for answers from an existing cache, config, help, completions, the MCP server, or the `site serve` rebuild-on-request.

### Consequences
- The async change rippled through `loadOne`, `exec`, the cache and the commands on the Bun side. The synchronous `analyseAll` stays for tests.
- The `site serve` rebuild runs in the Worker too, so the server no longer blocks the event loop during a rebuild (without a spinner).
- Phase granularity on Bun is one phase per input; there is no progress inside a single build.
- Analysis warnings go through the spinner's sink so they never interleave with a live frame.
