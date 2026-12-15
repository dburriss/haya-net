# MCP tools reference

`haya mcp` serves four tools to coding agents over the Model Context Protocol. The tools read the cache (see [Cache](#cache)),
so a question is answered without analysing the solution again. How to register and use them: [Use Haya with an AI coding agent](../how-to/use-haya-with-an-ai-agent.md).
Decision: [ADR026](../adr/ADR026-mcp-server.md).

- **C# only.** `Haya.Tool` serves it. `Haya.Bun` has no server and no query verbs yet (a tracked gap, see [ADR024](../adr/ADR024-query-cli-grammar.md)).
- **stdio.** The server reads JSON-RPC requests on stdin and writes replies on stdout. There is no network transport. The server stops as soon as stdin closes and may send no reply to requests still in flight, so a script must keep stdin open until it has read the replies (MCP clients do).
- **Server name** `haya`. Four tools: `find`, `show`, `relations`, `impact`. Names are the input: a tool takes a name as written
  (`PaymentService`, `Billing/Gateway`), never an id, although a full id (`app:billing_gateway`) is accepted too.
- **Compact text.** Each answer is plain text, one line per thing, with the same wording as `haya ... --format compact`
  (see [query commands](cli-query.md)) but without its `haya index · ...` header.

The examples below are from a run of `haya mcp` on the `examples/dotnet` solution (types only, so the `app` and `impact`
cases show their shape rather than real rows).

## Arguments common to the tools

| Argument | Type | Used by | Meaning |
| --- | --- | --- | --- |
| `name` | string, required | `show`, `relations`, `impact` | The thing to look up. Blank counts as missing. Matched as described under [Names](#names). |
| `entity` | string | all | The kind of thing: `system`, `app`, `owner`, `repo` or `type`. `impact` accepts only `app` and `system`. Omit it to try every kind. |

### Names

Resolution is the same as the CLI's ([query commands](cli-query.md#names)), with the kind chosen by `entity` or left open:

1. A full id matches exactly, with or without its kind prefix (`app:billing_gateway` or `billing_gateway`). An exact name beats a bare id, which beats a prefix match. A name matches its exact name, its qualified form (`System/App`, `App/Type`) or its id, ignoring case.
2. Otherwise a prefix or (for types) a suffix of the full name matches, at the first tier that has any match.
3. One match wins. Several at the same tier is an ambiguity answer (see [Errors](#errors)).
4. With `entity` omitted, an exact name wins over prefix matches in other kinds. When the exact name belongs to several kinds (an app and its main type often share one), the first kind in the order app, system, owner, type wins; pass `entity` to reach the others. A name that only prefix-matches things in several kinds is ambiguous.

When the name is not an exact match, the answer starts with `Resolved '<input>' to <kind> <qualified name>`.

## `find`

Search systems, apps, owners (teams), repos and types by name or topic, or list a kind or filter without terms.

| Argument | Type | Required | Default | Allowed values and meaning |
| --- | --- | --- | --- | --- |
| `terms` | string | no | none | Words to search for, split on spaces. Omit it, or give only blanks or `*`, to list instead (see below). |
| `entity` | string | no | every kind | `system`, `app`, `owner` or `type`. With `entity`, only that kind is listed. |
| `system` | string | no | none | A system name. Narrows apps, owners and types. A JSON array of names is also taken, and matches any of them. |
| `owner` | string | no | none | An owner name. Narrows systems, apps and types. Array as for `system`. |
| `repo` | string | no | none | A repository: its url, `org/repo` or the name at the end of it. Narrows systems, apps and owners. Array as for `system`. |
| `lifecycle` | string | no | none | A lifecycle value as the cache holds it. Narrows apps and types. Array as for `system`. |
| `tier` | string | no | none | A tier value as the cache holds it. Narrows apps and types. Array as for `system`. |
| `appKind` | string | no | none | `Api`, `Worker`, `Service`, `WebApp`, `Database` or `Queue`. Narrows apps only. Array as for `system`. |
| `tech` | string | no | none | A technology name. Narrows apps only. Array as for `system`. |
| `app` | string | no | none | `App` or `System/App`. Narrows types only (the app a type is in); it is not an app-name filter. To find an app by name put the name in `terms`; to list a system's apps use `system`. Array as for `system`. |
| `tag` | string | no | none | A tag. Narrows apps and types to those with it (any of several, as an array). Case is ignored. |
| `unused` | boolean | no | `false` | `true` keeps the apps nothing depends on (`used-by` 0). Narrows apps only. |
| `noUses` | boolean | no | `false` | `true` keeps the apps that depend on nothing (`uses` 0). Narrows apps only. With `unused`, the isolated apps. |
| `edges` | boolean | no | `false` | `true` adds, to each app row, the names it uses (`-> A, B`, or `-> (nothing)`), the same set `relations` lists going out at depth 1. For `entity=app` (or no `entity`, which lists apps); other kinds reject it. One call replaces a `relations` call per app. |
| `sort` | string | no | none | `name`, `density`, `density-cc`, `worst`, `size`, `types` or `annotated`. Orders the rows instead of ranking them, before `limit` cuts; the keys are those of `haya ls --sort` (see [the query reference](cli-query.md)). Metric keys are for systems and apps; types take `size` and `worst`, owners `name`. Rows with no measure come last. With `entity` set, a key that kind lacks is an error (`entity=owner does not take sort=density. Its sort keys: name.`); across kinds, a group that lacks the key stays in name order. |
| `descending` | boolean | no | `true` for a metric key, `false` for `name` | With `sort`: `true` lists the highest (or Z) first, `false` the lowest (or A) first. Without `sort` it is an error. |
| `limit` | integer | no | `20`, or `100` without terms | Most rows per kind. Values below 1 count as 1. |

**Listing.** Without terms (omitted, blank, or only `*`) `find` lists instead of ranking, by name, so "all apps" is
`find entity=app`. A filter without `entity` lists apps if they have every filter set (`appKind=Api`), else systems, else owners.
With no terms, no `entity` and no filter the answer is an error naming these forms. Filters no one kind shares (`appKind` with `app`) are an error naming them, and `entity=app` with `app` is rejected; both say what `app` filters and what to use instead. A truncated listing says
`... N more not shown: raise limit or narrow with a filter` before the `N shown of M` line.

Different filters combine with AND. A filter that a kind does not have leaves that kind out of the answer (for example
`appKind` lists apps only). With `entity=type`, a type search needs `app` or `system`, otherwise the answer is an error
("there are too many types to list at once").

**Code metrics.** Rows of apps and systems that were measured carry ` cog/100 1.4 worst 3 types 7` (cognitive complexity per 100 lines of code, the worst method's cognitive complexity, the number of measured types) before the summary, so `find entity=app sort=density` answers "which apps are the most complex". A listing of systems (`find entity=system`) ends with `unplaced: 12 types, 131 lines of code (in shared projects no app reaches)` when shared projects hold code no app reaches (the line comes before the `N shown of M` line). Details: [the query reference](cli-query.md).

**Connection counts.** An app row says how many things it uses, how many use it and how many users it has, so "which apps does nothing
depend on" is `find entity=app unused=true` and "which depend on nothing" is `find entity=app noUses=true`, one call each. `uses` counts what
`relations` lists going out, `used-by` what it lists coming in without users, `users` the people, mobile apps and agents among those. A
system node counts (an external service known only as a system is used); a broker is used by its publishers and consumers. See
[the query reference](cli-query.md) and [ADR031](../adr/ADR031-connection-counts.md).

The ranking is the search of the cache's mode: lexical (BM25) by default, or hybrid when the cache was built with
`haya cache build --search hybrid`. See [ADR023](../adr/ADR023-agent-query-index.md).

**Output:** one row per hit: apps first, then systems, owners, repos and the top types:

```
t:Example.CustomerPayment  type  CustomerPayment  Example/HayaEcomm.cs:103
t:Example.PaymentService  type  PaymentService  Example/HayaEcomm.cs:27
...
```

A row is `id  kind  name`, then `[lifecycle]` for a non-production app, an app's connection counts ` uses N used-by N users N`, ` — summary` when there is one (cut to 80 characters; for a class with `Important` and no responsibility, its description), and
the location (`file:line` for a type). A system or owner row ends with its app count. An owner's id is written `owner:<name>`.
If more types matched than are shown, a line says so and how to list them (`... N more types: find with entity=type and app=...`).
The last line is `N shown of M`, the rows shown against the total that matched. With no match the answer is `No matches.`
and it is not an error.

## `show`

Details of one system, app, owner, repo or type.

| Argument | Type | Required | Default | Allowed values and meaning |
| --- | --- | --- | --- | --- |
| `name` | string | yes | none | See [Names](#names). |
| `entity` | string | no | every kind | `system`, `app`, `owner`, `repo` or `type`. |
| `full` | boolean | no | `false` | Also lists members, constructors and the neighbours (up to 30 per side). |

**Output:** the first line is the id, kind and name, for example `t:Example.PaymentService  type  PaymentService`. Then the
fields that are known, one per line: `name` (the full name, when it differs), `at` (`file:line`), `responsibilities` (a list)
or `about`, `owner`, `system`, `app`, `repository`, `tech`, `kind` (the app kind), `tier`, `lifecycle`, `annotated` (types:
`yes` or `no`), `important` (types: `yes`, only when the type carries `[Important]`), and the link counts `links out: ...` and `links in: ...`, for example `references 1, inherits 1`. A system
or owner adds its roll-ups (`uses (rolled up)`, `used by (rolled up)`), and an owner its systems, apps and counts by lifecycle
and tier. A type whose collaborator links or `Important` name responsibilities prints them as the lines `responsibilities used:` (calls out), `serves:` (calls in) and `important for:`, and with `full` or in `relations` a link carries `(responsibilities used: ...)` or `(serves: ...)` beside its label; the json has `responsibilities` on a link and `noteworthyFor` on the type ([ADR045](../adr/ADR045-collaborator-responsibilities.md)). With `full`, the members, constructors and neighbours are listed as `out:` and `in:` lines with `->` and `<-`.

```
t:Example.PaymentService  type  PaymentService
name: Example.PaymentService
at: Example/HayaEcomm.cs:27
annotated: no
links out: references 1
links in: references 2
```

## `relations`

What something uses and what uses it.

| Argument | Type | Required | Default | Allowed values and meaning |
| --- | --- | --- | --- | --- |
| `name` | string | yes | none | See [Names](#names). |
| `entity` | string | no | every kind | `system`, `app`, `owner`, `repo` or `type`. |
| `direction` | string | no | `both` | `uses` (what it uses), `used-by` (what uses it) or `both`. |
| `depth` | integer or `"all"` | no | `1` | Steps to follow: a whole number of 1 or more, or `"all"` for the whole chain (each entity once, so cycles end). Another value is an error that points to `impact`. Systems and owners have one level only. |
| `edges` | string | no | every kind | Comma-separated link kinds to follow: `contains`, `references`, `inherits`, `uses`, `collaborates`. |
| `expand` | boolean | no | `false` | For a system, owner or repo: also list the app edges behind each roll-up count. |

**Output:** a root line (the same headline as `show`), then `uses:` and `used by:` sections (only the one asked for when
`direction` is set). Each link is a line, indented by level, with `->` for a link leaving the parent and `<-` for one arriving.
A link reads as its kind (`references`, `inherits`), `uses via ...` for a dependency with the types it passes through, or
`collaborates` (`publishes` or `consumes` for an event link) with its label and protocol in brackets, followed by the far end's headline. A system or owner lists
`-> <kind>  <name>  N edges` roll-ups instead.

Each tree ends with a completeness line that says how far the tree goes:

- `Complete at depth 1: 3 direct, 1 more at depth 2`: the direct links, and how many more lie beyond them.
- `Complete at depth 1: 2 direct, none more`: nothing lies beyond.
- `Complete at depth 2: 1 direct, 2 at depth 2`: the answer was asked at depth 2. At depth 3 or more the beyond count reads `at depths 2 to N`; with `"all"` it is `Complete at depth all: 2 direct, 5 further`.

A tree longer than about 60 lines is cut, says how many lines are left and tells you to narrow with `edges` or `depth=1`. In that
case no completeness line is given. With nothing linked, the tree says `(no links)`.

## `impact`

What is affected when an app or system goes down, directly or through other apps, and the teams that own them.

| Argument | Type | Required | Default | Allowed values and meaning |
| --- | --- | --- | --- | --- |
| `name` | string | yes | none | See [Names](#names). |
| `entity` | string | no | `app` or `system` | `app` or `system` only. |
| `throughEvents` | boolean | no | `false` | Also follow events to their consumers: an app that consumes (`Interaction = Consumes`) from what a down app publishes to (`Interaction = Publishes`) is affected too, and what depends on it. A trailing note says when queue links have no interaction. |

**Output:** a header `<name> down → N apps, M teams`, the affected apps by hop (`hop 1:`, then `  id  name  owner  needs <app>` or
`consumes <broker> from <app>` for event consumers), then `teams:` with each team's apps. If nothing depends on the thing,
the list says `(nothing depends on it)`.

The last line is the **count line** for both readings, so one call settles the question:

```
Complete: 3 apps, 2 teams (dependency reading; with events: same)
```

With `throughEvents=true` the first reading is `with events` and the other is `dependency reading`. `same` means the other reading
gives the same counts. An app or system with no apps in the cache gets the error `Nothing to analyse for ...`.

## In-band lines

Some answers carry lines that a person would see on stderr. The server puts them in the answer text instead, because an agent
does not see stderr.

| Line | Where | Meaning |
| --- | --- | --- |
| `Resolved '<input>' to <kind> <qualified name>` | first line of `show`, `relations`, `impact` | The name was not an exact match and this is what it was taken to be. |
| `Building cache for <inputs> ...` | first lines, on the question that builds | A build started (see [Cache](#cache)). |
| `Cached N entities in S s` | first lines, after a build | The build finished. |
| `N shown of M` | last line of `find` | Rows shown against matches. |
| `... N more types: find with entity=type and ...` | `find` | Types not shown; how to list them. |
| `Complete at depth ...` | after each `relations` tree | How far the tree goes. |
| `Complete: ...` | last line of `impact` | Counts for both readings. |
| `cache is older than <input>; run haya cache build` | last line of any answer | An input changed after the cache was built. The answer is still given. |
| `Cache is building (started N s ago), retry in ~30 s` | the whole answer | The build is still running. Not an error. |

## Errors

An error is an answer, not a protocol failure. The result has `isError: true` and the text says what to do. The session continues.

- **Unresolved name.** `No match for 'Nope'.` With `entity` set, `No app 'Nope'.` (or the other kind). It then lists
  `There is <kind> '<name>': repeat with entity=<kind>.` when another kind has the exact name, and `Did you mean:` with up to five
  close names of the same kind.
- **Ambiguous name.** `Ambiguous: 'Payment' matches 2. Repeat with name and entity set to one of:` followed by the candidates,
  each as `<kind>: <qualified name>` (up to 12, then a count). Repeat the call with one of those.
- **Invalid arguments.** `Unknown argument 'bogus' for show. Valid: name, entity, full.`, `Invalid entity 'thing'. Valid: system, app, owner, repo, type.`,
  `Invalid direction ...`, `Invalid depth ...`, `Unknown edge kind ...`, `Argument 'name' is required.`, `Argument 'full' must be true or false (got "yes").` (a wrong type names the value received)
  Arguments outside the schema are refused, not ignored. Boolean arguments also accept the strings `"true"` and `"false"` (any case); any other value is refused.
- **Unknown tool.** `Unknown tool 'x'. Tools: find, show, relations, impact.`
- **Cache problems.** No cache and nothing to build one from, several solutions with no way to choose, an unreadable cache, or a
  config error. The text gives the command to run (see [Cache](#cache)).
- **Unexpected failure.** `haya mcp failed: <message>`.

## Cache

`haya mcp` answers from the cache in a directory, never from source. Source is read only when a cache has to be built.

**Where.** `--cache <dir>` if given, else `cache.path` (config or `HAYA_CACHE__PATH`), else `.haya/cache`. Relative paths are
relative to the folder the server starts in.

**Start.** The server starts at once and analyses nothing. The cache is read on the first tool call.

**First call.**

- If `index.json` exists and `--refresh` is not given, the cache is loaded. No analysis runs.
- If there is no `index.json`, or `--refresh` is given, the cache is built in the background from the first of:
  the `--input` paths; with `--refresh`, the inputs the existing index recorded; `cache.inputs`; the single `*.sln` in the folder.
  Several solutions, or none, is an error.
- The build's progress lines go in the answer. If the build is not done after 45 seconds, the call answers
  `Cache is building (started N s ago), retry in ~30 s`. The build carries on, and later calls wait on it.

**Each later call.** The modification time of `index.json` is checked. If another process rebuilt it (`haya cache build`),
the new cache is loaded for the next answer. If the cache directory was deleted (`haya cache clear`), the next call builds it again.

**Staleness.** When an input file is newer than the cache, every answer ends with `cache is older than <file>; run haya cache build`.
The server does not rebuild by itself. `haya cache build` updates the cache in place; `--refresh` on the server rebuilds at the first call of a session.

**Search mode.** `find` ranks with the mode the cache was built with (lexical or hybrid). Hybrid needs a model that is downloaded on
first use (see [ADR023](../adr/ADR023-agent-query-index.md)).

Keep the cache out of git: `.haya/cache/` is ignored in this repository.

## Transport and output

- **stdout is JSON-RPC only.** The server points the console's standard output at stderr before anything else runs, so a stray
  print, a Roslyn or MSBuild warning cannot corrupt the protocol. Diagnostic text goes to stderr, and agents do not see it.
- **Progress goes in the answer,** as in-band lines (above), not on stderr.
- **No prompts.** The server never asks a question. A request it cannot answer is an error answer.
- **Concurrent calls** are served one at a time.

## Command

```sh
haya mcp [--cache <dir>] [--input <path>]... [--refresh]
```

| Flag | Meaning | Default |
| --- | --- | --- |
| `--cache <dir>` | Cache directory. | `.haya/cache`, or `cache.path` |
| `--input <path>` | A solution or describe file to build the cache from when there is none. Repeatable. | `cache.inputs`, then the single `*.sln` in the folder |
| `--refresh` | Rebuild the cache from its inputs at the first call of the session. | off |

`haya mcp` takes no positional inputs. It is listed under **Other** in `haya --help`, and see the [CLI reference](cli.md).
