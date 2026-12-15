# Query commands reference

Commands to explore an analysed code base from the terminal. They read a cache (see [Cache](#cache)), so a question is
answered without analysing the solution again. Both CLIs have them, with the same flags, output and exit codes; the differences are under [TypeScript CLI](#typescript-cli). Design: [ADR024](../adr/ADR024-query-cli-grammar.md).

```
haya system  ls | show <name> | uses <name> | used-by <name> | impact <name>
haya app     ls | show <name> | uses <name> | used-by <name> | impact <name>
haya owner   ls | show <name> | uses <name> | used-by <name>
haya repo    ls | show <name> | uses <name> | used-by <name>
haya type    ls | show <name> | uses <name> | used-by <name>
haya find [<terms>...]
haya cache build [<input>...]
haya cache clear
```

| Verb | Answers |
| --- | --- |
| `ls [terms...]` | The things of that kind, by name, or ranked by the terms. `type ls` needs `--app` or `--system`. |
| `show <name>` | What is known: description (an app's own `[App]` description; a responsibility only when it has none), owner, tech, who uses it and what it uses. A type also shows its source, members and dependencies (in compact output, `--full` adds the members). |
| `uses <name>` | What it uses. For a type: the components it reaches in code ([ADR018](../adr/ADR018-component-dependencies.md)). |
| `used-by <name>` | What uses it. |
| `impact <name>` | The apps that break if it goes down, directly or through others, and the teams affected, plus the users (people, agents, mobile apps) of it or of any affected app. Users are listed apart and are not counted as apps or teams. `system` is the union of its apps. |

An `owner` is derived from the owner names on apps and systems. Its `show` lists what it owns, with counts by lifecycle and by tier,
and `uses` and `used-by` roll up its apps. The same roll-up applies to a `system`: it shows the other systems or owners with an edge
count, and `--expand` lists the app edges. Edges inside the system or owner are left out.

A `repo` is derived the same way, from the `Repository` of the apps. It is named by its short form (`org/repo`) and its id is the normalised
url: a slug such as `org/repo` is expanded with the repository settings (`repository.baseUrl`, ADR037; github.com when none are set), and a
trailing `/` and `.git` are dropped, so two spellings of one repository are one `repo`. Apps that name no repository are listed as `(unknown)`.
`repo show` lists the url, systems, owners, apps and counts by lifecycle and by tier, and `uses` and `used-by` roll up its apps' edges to
the repositories at the other end, so the links that cross a repository boundary are visible. A `repo` is named by its url, `org/repo`, or the
name at the end of it when that is unique. It has no `impact`.

## Names

A `<name>` is what you see in the docs and diagrams, not an id. The noun fixes the kind, so `haya app show Gateway` only looks at apps.

1. A full id (`app:billing_payments_api`) matches exactly, with or without its kind prefix (`billing_payments_api`). An exact name takes priority over a bare id.
2. Otherwise, case-insensitively: the exact name, then (types) the end of the full name, then a prefix.
3. `System/App` picks between two apps with the same name (`Billing/Gateway`). `App/Type` and `System/App/Type` do the same for types.
4. One match wins. Several at the same level is an error that lists the names to copy. It never guesses.
5. No match lists the closest names of the same kind, and says when the name is another kind: `There is a system 'Billing': haya system show Billing`.

## Flags

On every verb:

| Flag | Meaning |
| --- | --- |
| `--format auto\|text\|compact\|json` | `auto` (default) is compact when the output is redirected, text on a terminal. |
| `--json` | Shorthand for `--format json`. |
| `--cache <dir>` | Cache directory (default `.haya/cache`, or `cache.path`). |
| `--input <path>` | Solution or describe file to build the first cache from. Can be repeated. |
| `--refresh` | Rebuild the cache from its inputs before answering. |
| `--no-color` | Plain help and errors. Flap colours them on a terminal and not when piped, with `NO_COLOR` set or `TERM=dumb`. Query answers are never coloured. Works anywhere on the line. |
| `--ids` | Text only: show ids next to names. |

On `ls` and `find`, filters. Different filters combine with AND, a repeated filter matches any of its values. A filter a noun does
not have is an error on `ls`, and leaves that kind out of `find`.

| Filter | `system` | `app` | `owner` | `repo` | `type` |
| --- | :-: | :-: | :-: | :-: | :-: |
| `--system` | | yes | yes | yes | yes |
| `--owner` | yes | yes | | yes | yes |
| `--repo` (url, `org/repo` or name) | yes | yes | yes | | |
| `--lifecycle` | | yes | | | yes |
| `--tier` | | yes | | | yes |
| `--kind` (app kind) | | yes | | | |
| `--tech` | | yes | | | |
| `--app` | | | | | yes |
| `--tag` | | yes | | | yes |
| `--unused` | | yes | | | |
| `--no-uses` | | yes | | | |
| `--edges` | | yes | | | |

`--tag` is case-insensitive. On an app it is the app's own tags; on a type it is the type's own tags (a class's tags over all its attributes), not its app's. `find` also matches a tag as a search term.

`--unused` and `--no-uses` are switches, not value filters. `--unused` keeps the apps nothing depends on (`used-by` is 0, see below), `--no-uses`
the apps that depend on nothing (`uses` is 0); together they keep the isolated apps. They are rejected on `system`, `owner`, `repo` and `type` `ls`, and leave those kinds out of `find`.

`--edges` is a switch that adds output rather than narrowing: each app row of `ls` and `find` also lists the names it uses, the entries `haya app uses <name>`
gives at depth 1 (apps, system nodes and brokers; not users, not class level nodes), distinct and in name order, so a question over every dependency is one
call, not one `uses` per app. Compact ends the row with ` -> A, B` (` -> (nothing)` when it uses nothing), text puts `-> A, B` on a wrapped cell, JSON adds
`usesNames` (a list, empty when it uses nothing) to the app row. It combines with every filter (`app ls --edges --system Billing`) and is rejected on `system`,
`owner` and `type`. Names are bare names; the JSON row also has `system`. See [ADR032](../adr/ADR032-bulk-edge-listing.md).

**Sorting.** `ls` and `find` take `--sort <key>`, which orders the rows instead of by name (or, with terms, instead of by relevance), before `--limit` and `--offset` cut. `--asc` and
`--desc` set the direction and need `--sort`; giving both is an error.

| Key | Orders by | `system` and `app` | `type` | `owner` and `repo` |
| --- | --- | :-: | :-: | :-: |
| `name` | the name, A to Z (`--desc` for Z to A) | yes | yes | yes |
| `density` | cognitive complexity per 100 lines of code | yes | | |
| `density-cc` | cyclomatic complexity per 100 lines of code | yes | | |
| `worst` | the cognitive complexity of the worst single method | yes | yes | |
| `size` | lines of code | yes | yes | |
| `types` | the number of measured types | yes | | |
| `annotated` | the share of the lines of code that is in annotated types | yes | | |

The metric keys put the highest first unless `--asc` is given: `haya app ls --sort density` lists the most complex apps first. The values compared are the raw ones, not the rounded
text. A row with no value (the code was not measured, or there is nothing to divide by) always comes last, whichever way the list runs, and is never taken as 0. Rows that tie are in name
order (lower-cased name, then `System/App`, then id), so the order is the same in both CLIs. A key a noun lacks is an error naming the keys it has
(`owner does not have --sort density. Its sort keys: name.`). In `find`, `--sort` replaces the ranking in each group before its cap; in a search across several kinds a group that lacks the
key (owners, and types for a key other than `size` and `worst`) stays in name order instead of failing, while `find --sort` on one kind, or with no terms (which lists), is an error as in `ls`.

**Connection counts.** Every app row of `ls` and `find` (and the apps listed by `system show` and `owner show`) carries three counts of its direct links, so a
question such as "which apps does nothing depend on" is one call, not one `used-by` per app:

| Count | Meaning |
| --- | --- |
| `uses` | What the app depends on: the number of entries in `haya app uses <name>`. These are the apps it calls, reads, writes, publishes to or consumes from, and the system nodes it names (an external service known only as a system counts: it is used). |
| `used-by` | What depends on the app: the entries in `haya app used-by <name>` that are not users. A broker is used by both its publishers and its consumers (ADR030). |
| `users` | The people, mobile apps and agents (`[User]`) that use it. Users are never apps, so they are not in `used-by`; `used-by` + `users` is the length of `app used-by`. |

Compact: `app:identity_auth_api  app  AuthApi uses 1 used-by 2 users 0 — Signs customers in`. Text: `uses 1 · used-by 2 · users 0` in its own column. JSON: `uses`, `usedBy` and
`users` as numbers on the row (added without a schema bump). A count is the same walk `uses` and `used-by` make, depth 1 over collaborations. Systems, owners and types have no counts.
A collaborator-only broker with no `[App]` is an app node, so it has them.

**Code metrics.** `app show`, `system show` and `type show` print the size and complexity of the code when the cache holds it (it always does: the cache is built with
the metrics on, see [ADR038](../adr/ADR038-code-metrics.md)). An app or a system shows its roll-up over all the types analysed: `Code` (types, how many are annotated, lines of
code), `Complexity` (cyclomatic and cognitive, summed), `Per method` (the typical method, and the worst one), `Density` (complexity per 100 lines of code, so a large calm app
and a small knotty one compare) and `Annotated` (the share of types and of lines that carry a Haya attribute). A type shows `Metrics`: lines, lines of code, cc, cognitive and
methods. An average is `-` when there is nothing to divide by. JSON has a `metrics` object with the raw values only (`types`, `annotatedTypes`, `annotatedLloc`, `loc`, `lloc`,
`cc`, `cogc`, `methods`, `maxCc`, `maxCogC` for an app or system; the last seven for a type); derive the averages from the sums. Test code is not measured. In a project that holds
several apps, a type counts in each app whose annotated classes reach it, and a system counts each type once.

The rows of `ls` and `find` show the same numbers in short, for apps and systems, so a list can be read and sorted by them:

- Text adds three columns when any row on the page has metrics: `cog/100 1.4` (cognitive complexity per 100 lines of code), `worst 3` (the cognitive complexity of the worst method) and
  `annotated 94%` (the share of the code in annotated types). A row that was not measured has `-` in each. A page with no measured row has no extra columns.
- Compact adds one segment before the summary, so a clipped line keeps it: `cog/100 1.4 worst 3 types 7` (types is the number of measured types). A row that was not measured has none.
- JSON adds the raw `metrics` object to an app or system row (as in `show`), and to a type row its own seven values. It is left out when nothing was measured; derived averages are never written.

The types of shared projects that no app reaches are counted once, as `unplaced`. `system ls` ends with a line after the system rows (before the note about more pages, if any), in text and in
compact: `unplaced: 12 types, 131 lines of code (in shared projects no app reaches)` (`1 type` when there is one). JSON has a top-level `unplaced` object next to `items`, with the same raw
values as `metrics`. The line is left out when there is no such code, or none of it was measured.

Also: `ls --limit N --offset N` (they cut after `--sort`); `uses` and `used-by`: `--depth N|all` (a whole number of 1 or more, default 1; `all` follows links until nothing new is reached, each entity once, so cycles end; for the apps and teams a failure reaches, `impact` is the better fit; systems and owners have one level only), `--edges contains,references,inherits,uses,collaborates`, and
`--expand` on `system`, `owner` and `repo`; `impact --through-events` (follow `Interaction = Publishes` to `Consumes` of the same queue, broker or app; says how many queue links have no interaction); `type show --full` (compact only).

`find` needs terms or a filter. With filters and no terms it lists what they select, as `<noun> ls` does, for the first of apps, systems, owners, repos that has
every filter set (`haya find --kind database` lists the database apps, the same as the MCP `find`). With neither, or with filters no one kind shares, it is an error.

`find` prints apps, systems, owners and repos first, then the top 5 types with a `(N more, haya type ls ...)` line.

## Output

- **text**: names, aligned columns, no index header. Types show `file:line`.
- **compact**: one line per hit, with ids, and a first line `haya index · <age> · <n> entities`. The format the agent evaluations measured.
- **json**: the stable contract, `"schema": 1`, with ids and names. A relation uses `uses` and `usedBy`. `impact` has `apps`, `teams` and `users` (`{ entity, uses }`; `users` was added without a schema bump). A name that does not
  resolve gives `{ "schema": 1, "error": "not_found" | "ambiguous", "noun", "input", ... }`.

Everything that is not the answer (index built, index stale) goes to stderr.

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | Answered, including "no results" for `find` and `ls`. |
| 1 | Usage error (unknown verb, a filter the noun lacks, `type ls` without `--app` or `--system`), unreadable input, no index and nothing to build one from. |
| 2 | A name did not resolve, or matched several things (`show`, `uses`, `used-by`, `impact`). |

## Cache

`haya cache build [<input>...]` builds the cache: a solution or describe file, falling back to `cache.inputs` and then the single `.sln` in
the current directory (`--cache <dir>`, `--search lexical|hybrid`, `--include-references`, `--include-assembly`, `-v` as for the generators). The first
query with no cache builds one the same way, so you rarely need the command. A query on a cache older than the newest source file under its inputs (`.cs`, `.fs`, `.ts` and project files, not `bin`, `obj` or
`node_modules`) prints `cache is older than Api/Shop.cs; --refresh to rebuild` and still answers. A cache with 0 entities says so, since
every answer from it is empty. It also writes `names.txt`. See [ADR023](../adr/ADR023-agent-query-index.md)
and [ADR025](../adr/ADR025-cache-command.md).

`haya cache clear [--cache <dir>]` deletes the cache directory and prints `Cleared <dir>`. It refuses (exit 1) unless the directory holds an
`index.json`, so a wrong `--cache` cannot delete an unrelated folder. A directory that does not exist prints `Nothing to clear (<dir>)` and exits 0.

The index format is 0.9 ([ADR045](../adr/ADR045-collaborator-responsibilities.md)); a cache of an older format is rebuilt with `--refresh` or `haya cache build`.

Keep `.haya/cache/` out of git.

## TypeScript CLI

The Bun CLI (`src/Haya.Bun`) has the same verbs, flags, output and exit codes, and the same cache: it writes `index.json` and `names.txt` in the
.NET format, so a cache built by either tool is read by the other. Where it differs:

- It builds the cache from a `tsconfig.json`, a directory holding one, or describe files, and falls back to `cache.inputs` and then the
  single `tsconfig.json` in the current directory (not a `.sln`). Its stale note watches the `.ts`, `.tsx`, `.mts`, `.cts`, `package.json` and
  `tsconfig.json` files under the input's directory (not `node_modules`, `dist`, `bin`, `obj`).
- Search is lexical only: `find` and `ls <terms>` rank with the query layer's own score, without Ferret, so a loose term can find different things
  than on .NET (exact names answer the same). `cache build --search hybrid` stops with an error (exit 1); it writes no Ferret index or `docs/`.
- No `haya mcp`, no `haya completions`, and no `--include-references`, `--include-assembly` or `--verbose` (they are about C# references).
- Types in `type ls`, `show` and `uses` are named without a namespace (TypeScript has none).

## Completion

`haya completions <shell>` prints the completion script (`bash`, `zsh`, `fish`, `powershell` or `nushell`; anything else is a usage
error, exit 1). Load it as described in [Enable shell completion](../how-to/enable-shell-completion.md). The script calls back into
`haya` for names (`HAYA_COMPLETE=<shell> haya app show Pa`).

- Each noun completes only its own names: `app` completes app names and `System/App`, `system` systems, `owner` owners, `repo` repositories (`org/repo`). `type` and the
  terms of `find` and `ls` complete nothing.
- The callback reads only `names.txt` beside `index.json`, one `<noun><TAB><name>` per line. A cache build writes it, and the next query
  writes it for an older cache. With no cache it returns nothing and builds nothing. It uses `cache.path` or the default directory.
- Names are filtered by prefix, ignoring case. If more than `completion.max` (default 20, `0` for no cap) match, it returns nothing.
- It never prints an error. Each setting stands on its own: an invalid `completion.max` (or a config file that cannot be read) is ignored and the default is used for that setting only, so a valid `cache.path` still applies. The query commands themselves still stop on an invalid value.
