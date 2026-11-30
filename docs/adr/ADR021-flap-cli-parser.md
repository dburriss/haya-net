# ADR021: Flap replaces Argu as the CLI parser

Date: 2026-11-29  
Status: Accepted  
Author: dburriss

### Context
The query CLI (noun-verb grammar, name completion, did-you-mean) needs more than Argu gives: dynamic completion of entity names,
a pure parse that returns a `Result`, and a command tree that does not depend on reflection. [Flap](https://github.com/dburriss/flap)
is a clap-style, reflection-free parser for F# that offers these. Migrating first keeps the query work free of parser churn.

### Decision
- `Haya.Tool` parses with Flap `0.0.2` (beta, pinned exactly). Argu is removed outright, with no shim.
- The command tree is plain Flap `Command` values in a new project, `src/Haya.Cli`, that references only Flap and `Haya.Core`. The
  mappers from `Matches` to the `Haya.Core` command records, and execution, stay in `Haya.Tool`.
- `Program.fs` uses `Command.tryParseWithTty`. Help exits 0. Every usage error exits 1, not Flap's clap-style 2, so that exit 2
  stays free for "a name did not resolve" in the query commands.
- Subcommands are grouped in `--help` with `Command.helpHeading` (Flap 0.0.2): Explore, Generate and Other. Help and errors are
  coloured by Flap on a terminal and plain when piped, with `NO_COLOR`, or with `TERM=dumb`; `--no-color` (a global flag) sets
  `Command.colour ColourChoice.Never`. Haya adds no colour of its own.
- Flags, help text and behaviour of `crc`, `describe`, `diagram`, `backstage`, `datadog` and `config` are unchanged (checked by diffing
  their output for `examples/dotnet/Example.sln` before and after, and by `bun run parity`). The input path may now appear anywhere
  on the line, not only last. `haya <command> --help` now exits 0 (Argu exited 1).

### Consequences
- Help layout is clap-style and long lines are not wrapped.
- Flap 0.0.2 needs FSharp.Core 11, so `Haya.Cli`, `Haya.Tool` and the test project set
  `FSharpCoreImplicitPackageVersion` to 11.0.101. Any project that references `Haya.Cli` needs the same.
- **Haya.Bun still uses yargs.** Fable cannot compile Flap from the NuGet package, because it ships a DLL and no F# sources
  ("Fable packages must include F# sources"). Sharing the command tree with Bun needs Flap to ship sources, or a project reference
  to its sources. Tracked as a gap; the two CLIs share flags and help text only by hand until then.
