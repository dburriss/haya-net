# ADR024: A noun-verb query CLI with name resolution

Date: 2026-11-29  
Status: Accepted  
> Command, flag, config keys and directory were later renamed from `index` to `cache` in [ADR025](ADR025-cache-command.md); this text uses the new names.
Author: dburriss

### Context
ADR023 added an index and a PoC `haya query` for coding agents. It was shaped by one reader: ids were the interface, `find` was
dominated by types, every answer started with an index header, and the vocabulary was graph jargon (`neighbours`, `--direction`).
People need a way to explore the architecture from a terminal. The design and its rationale are in
`research/haya-query-cli-design.md`.

### Decision
- **Grammar: `haya <noun> <verb> [<name>]`.** Nouns are `system`, `app`, `owner`, `repo` and `type`. Verbs are `ls`, `show`, `uses`,
  `used-by`, and `impact` (on `system` and `app` only). `find <terms...>` stays top level because search crosses kinds, and `cache`
  (`build`, `clear`) and the generators (`crc`, `describe`, `diagram`, `backstage`, `datadog`, `config`) keep their verb-first shape. `haya query` is
  removed, with no alias. Say app and system, never container.
- **Names, not ids.** Resolution is a pure function in `Haya.Core` (`Resolve.resolve`). A full id matches exactly. Otherwise the
  noun fixes the kind and the match is case-insensitive: exact name, then (types) a suffix of the full name, then a prefix.
  `System/App` qualifies a name that exists in two systems. One match wins. Several at the same tier is an error that lists the
  qualified forms. A miss lists fuzzy-ranked suggestions of the same kind, and says when the name is an exact match of another kind
  ("There is a system 'Billing': haya system show Billing"). It never guesses. `--fuzzy` is **not** built; fuzzy resolution waits for
  better fuzzy features in Ferret.
- **Filters.** `ls` and `find` take `--system --owner --repo --lifecycle --tier --kind --tech --app`. Different filters AND, a repeated
  filter ORs. A filter a noun does not have is rejected on `ls`. `type ls` needs `--app` or `--system`. A type's owner, lifecycle
  and tier come from its app.
- **`owner` is derived** from the owner names on apps and systems. No new attributes and nothing new in the index. `system` and
  `owner` `uses`/`used-by` roll up the edges of their apps with a count (`--expand` lists them), and skip edges inside themselves.
- **`repo` is derived** the same way, from the `Repository` of the apps (normalised: a slug expanded with the repository settings, `.git` and a
  trailing `/` dropped; none is `(unknown)`). It rolls up like `owner` and has no `impact`. Added later, with a `--repo` filter on apps, systems and owners.
- **Formats.** `--format auto|text|compact|json`, `--json` as shorthand. `auto` is compact when stdout is redirected and text on a
  terminal, so agents get the measured format with no flag. Compact keeps the PoC's format and its `haya index · ...` header (kept as is, see ADR025). Text
  is for people and has no header. JSON is the stable contract (`"schema": 1`), with `uses` and `usedBy` (ADR022). Anything that is
  not the answer goes to stderr.
- **Exit codes.** 0 answered (including "no results" for `find`). 1 usage error, unreadable input or internal error. 2 a name did
  not resolve or was ambiguous. With `--json`, the not-found or ambiguous object is printed on stdout and the exit code is still 2.
- **Cache lifecycle.** The first query with no cache builds one from `--input`, then `cache.inputs` in config, then the single `*.sln`
  in the current directory, and says so on stderr. Several or none fail with "run `haya cache build ...`". A stale cache (older than its
  newest input) prints one stderr line and still answers. Only the first build and `--refresh` ever build.
- **Completion.** Name arguments use Flap's dynamic completion over a `names.txt` that `haya cache build` writes beside `index.json`, one `<noun><TAB><name>` per line so a noun completes only its own names, capped by `completion.max`; `haya completions <shell>` prints the script. The
  completer never decodes the index and never triggers a build, and is answered before any Roslyn or index work.
- **Layers.** `Haya.Core`: `Index.fs` (model, persistence), `Resolve.fs`, `Query.fs` (records and queries), `QueryText.fs` (text,
  compact and JSON, no ANSI). `Haya.Cli`: the command tree. `Haya.Tool`: `Commands/Query.fs`, `IndexStore.fs`, `Completions.fs`.

### Consequences
- `impact`, the most useful command, is three words (`haya app impact X`). Completion helps, and a shortcut can be added if real use
  asks.
- **Gap: Haya.Bun has no query verbs.** `Index`, `Resolve`, `Query` and `QueryText` compile under Fable, but the Bun CLI is on yargs
  and cannot share the Flap command tree (ADR021). Wiring the nouns into Bun is a follow-up.
- Gaps in this version: the answers of the explore verbs are never coloured (only Flap's help and errors are); completion does not complete types (too
  many; names are capped by `completion.max`), does not quote a name with spaces typed by hand (the shell quotes what it inserts),
  and cannot see a `--cache` flag on the line being completed; `find --kind` is the app-kind filter, so there is no way to narrow `find`
  to one kind of result yet (use the noun's `ls`).
- The agent-facing surface (MCP or CLI) is decided by the evals, not here.
