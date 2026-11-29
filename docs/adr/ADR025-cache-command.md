# ADR025: `haya index` becomes `haya cache build | clear`

Date: 2026-11-29  
Status: Accepted  
Author: dburriss  
Renames: vocabulary of [ADR023](ADR023-agent-query-index.md) and [ADR024](ADR024-query-cli-grammar.md)

### Context
The snapshot the explore commands read (`.haya/index`) is derived data. Nobody has to build it: the first query builds it
(ADR024), and `--refresh` rebuilds it. The explicit `haya index` command is for CI and for people who want to warm it, so it is
rarely typed. There was also no way to remove it. "Index" was the PoC's word, from when the snapshot was a search index for agents.

### Decision
- `haya index` is renamed `haya cache build [<input>...]`, with the same flags (`--cache`, `--search lexical|hybrid`,
  `--include-references`, `--include-assembly`, `-v`). New: `haya cache clear [--cache <dir>]`, which deletes the cache directory.
- Renamed together, so one word is used everywhere a person sees it: the flag `--index <dir>` is `--cache <dir>` (on every explore
  verb and on both cache commands), the config keys `index.path` and `index.inputs` are `cache.path` and `cache.inputs`
  (`HAYA_CACHE__PATH`, `HAYA_CACHE__INPUTS`), the default directory `.haya/index` is `.haya/cache`, and the stderr, help and error
  wording says cache ("cache is older than X.sln", "Building cache for X.sln ...", "Cached N entities").
- `cache clear` safety rule: it refuses (exit 1, nothing deleted) unless the directory contains an `index.json`, so a wrong
  `--cache` can never wipe an unrelated folder. A directory that does not exist prints `Nothing to clear (<dir>)` and exits 0.
  Success prints `Cleared <dir>`.
- Deliberately kept: the persisted file names inside the directory (`index.json`, `names.txt`, `docs/`, `ferret/`), the compact
  format's first line `haya index · <age> · <n> entities` (the agent evaluations measured that exact text), JSON field names, and
  the internal F# names (`Index`, `IndexStore`). "Index" still means the search index where ADR023 uses it so.
- No alias for the old names: the project is in beta. `haya index` is an unrecognized subcommand and `--index` an unknown flag.

### Alternatives considered
- `scan`: reads as a read-only check, but the command writes.
- `refresh`: already the name of the `--refresh` flag, and has no clear counterpart.
- `sync`: suggests two sides kept in step, and implies network or incremental behaviour that is not there.
- `analyze`: names the step, not the result, and the generators also analyse.

### Consequences
- Breaking for anyone who scripted `haya index`, passed `--index` or set `index.path` / `index.inputs`. A leftover `.haya/index/`
  is not read and can be deleted by hand; add `.haya/cache/` to `.gitignore`.
- Shell completion reads `names.txt` from the new default directory.
