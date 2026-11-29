# Haya query CLI for humans: design proposal

Note: the command, flag, config and directory names in this document (`haya index`, `--index`, `index.path`, `index.inputs`, `.haya/index`) were later renamed to `haya cache build|clear`, `--cache`, `cache.path`, `cache.inputs`, `.haya/cache` ([ADR025](../docs/adr/ADR025-cache-command.md)).

Status: implemented on `main` (ADR024), except `--fuzzy`, `--no-color` colour, `haya completions` and Bun parity. Kept as the design record. Grammar: noun-verb (see [Command shape](#command-shape)).
Context: [agent-code-context.md](agent-code-context.md), [agent-code-context-results.md](agent-code-context-results.md),
ADR023 (the PoC index and `haya query`).

## Why this document

The PoC CLI (`haya index`, `haya query find | neighbours | get | impact`) was shaped by one reader, a coding agent
paying per token. The evals say that shape works for agents. It was never designed for a person typing at a terminal,
and the CLI will keep existing next to an MCP server for agents. This document designs the CLI for the person, and
treats the agent surface as a separate, measured decision (see [Relationship to the MCP server](#relationship-to-the-mcp-server)).

Mock-ups below use the real eval sample data (`evals/sample-data/Billing`, `Ordering`, `Shipping`). The "today" blocks
are real output from the PoC build. The "proposed" blocks are mock-ups of the format, not output.

## What is wrong for a human today

Observed by running the PoC against the sample data:

1. **Ids are the interface.** `get`, `neighbours` and `impact` take ids such as `app:billing_fraud_check`. A person
   types `PaymentsApi`:

   ```
   $ haya query get app:PaymentsApi
   Error: No entity app:PaymentsApi. Try: haya query find <name>
   Did you mean: t:Shop.Billing.PaymentsApi.AttemptIds, t:Shop.Billing.PaymentsApi.AttemptStore, ...
   ```

   The real id is `app:billing_payments_api`. The suggestions list types, though the person plainly meant an app.
2. **`find` is dominated by noise.** `haya query find fraud` returns two apps and then 18 of 89 types (`FraudFlags`,
   `FraudHealth`, `FraudSettings`), each with a source path, then "71 more". Apps and systems are what a person asks
   about first.
3. **Every answer starts with `haya index · just now · 997 entities`.** It is useful for an agent judging staleness and
   noise for a person, and it goes to stdout, so it ends up in pipes.
4. **Vocabulary is graph jargon.** `neighbours`, `--direction out|in|both`, `--edges kinds`, `<-  collaborates`. A person
   asks "what does this call?" and "who calls this?".
5. **The command group hides the verbs.** `haya query` has to be typed before every question, and `haya --help` lists it
   as one line next to the generators.
6. **`impact` is the best command and the least reachable one.** It answers the question people actually have ("what
   breaks if this goes down?") but needs an id first.
7. **No exit-code or completion story.** "Not found" and "ambiguous" are both `Error:`, and nothing completes names.

## Principles

- **Names, not ids.** A person types what they see in the docs and diagrams. Ids stay as the stable key in `--json`.
- **Apps and systems first.** Types are the detail level. They are their own noun, and `find` lists them last and capped.
- **Verbs match questions.** `ls`, `show`, `uses`, `used-by`, `impact`, `find`. No graph terms in the default surface.
- **Readable by default, parseable on request.** Text for people, `--json` for scripts, one compact format for agents.
- **Quiet on success.** Anything that is not the answer goes to stderr, and only when it matters.
- **No C4 jargon.** Say app and system, never container (the project's naming rule).
- **Beta: break freely.** No `query` aliases or shims. The old shape is removed outright.

## Command shape

The grammar is `haya <noun> <verb> [<name>] [flags]`. Decided: noun-verb, singular nouns, `ls` for listing, `uses` and
`used-by` for relationships. The generators (`crc`, `describe`, `diagram`, `backstage`, `datadog`, `config`) and `index` keep
their verb-first shape, and `find` stays top-level because search crosses kinds.

```
haya system  ls | show <name> | uses <name> | used-by <name> | impact <name>
haya app     ls | show <name> | uses <name> | used-by <name> | impact <name>
haya owner   ls | show <name> | uses <name> | used-by <name>
haya type    ls | show <name> | uses <name> | used-by <name>
haya find <terms...>                     ranked search across systems, apps, owners and types, grouped by kind
haya index [<sln|describe file>...]      build or refresh the index (also happens implicitly, see below)
```

| Verb | `system` | `app` | `owner` | `type` |
| --- | --- | --- | --- | --- |
| `ls [terms...]` | yes | yes | yes | yes, needs `--app` or `--system` |
| `show <name>` | yes | yes | yes | yes |
| `uses <name>` | rolled up from its apps | yes | rolled up from its apps | component dependencies (ADR018) |
| `used-by <name>` | rolled up | yes | rolled up | yes |
| `impact <name>` | rolled up from its apps | yes | no | no |

`impact` is app-level (ADR023). `system impact` is the union of its apps' impact. `owner` has no `impact` in v1 because
`app impact` already lists the affected teams. `type` has none because impact does not apply below the app.

| Today | Proposed | Notes |
| --- | --- | --- |
| `query find <terms>` | `find <terms>` | grouped by kind, types last and capped; `--kind` narrows |
| `query find --kind app --system X` | `app ls --system X` | browsing, see [Browsing](#browsing-ls) |
| `query get <id>` | `<noun> show <name>` | `--full` stays |
| `query neighbours <id> --direction out` | `app uses <name>` | |
| `query neighbours <id> --direction in` | `app used-by <name>` | |
| `query neighbours <id> --direction both` | `uses` plus `used-by`, or `show` | `show` already lists both sides |
| `query impact <id>` | `app impact <name>` | `--through-events` stays |
| `query <x> --refresh --input --index` | same flags on every verb | unchanged meaning |

Shared flags on every verb: `--format auto|text|compact|json` (see below), `--json` as shorthand for `--format json`,
`--index <dir>`, `--input <path>`, `--refresh`, `--no-color`. On verbs that take a `<name>`: `--fuzzy`
(see [Fuzzy matching](#fuzzy-matching)). Verb-specific flags keep their PoC meaning: `uses|used-by --depth 1|2 --edges kinds`,
`impact --through-events`.

### Why noun-verb

- **The noun fixes the kind.** The resolver searches one kind, so `app show Gateway` cannot be ambiguous with a type, and the
  person need not know ids or tiers.
- **Types stop drowning apps.** `type` is its own noun, so there is no `--types` / `--all` widening flag on `find` or `ls`.
- **Help scales.** `haya --help` has two groups, Explore (the nouns and `find`) and Generate. `haya app --help` lists what an
  app can do. Further kinds (events, people) add a noun without crowding the top level.
- **Cost accepted:** the best command, `impact`, is three words (`haya app impact X`). Completion helps. A shortcut can be
  added later if real use asks for one.

### Browsing (`ls`)

```
haya <noun> ls [terms...] [filters] [--limit N --offset N]
```

- Without terms it filters and sorts by name. With terms it ranks by relevance, the same ranking as `find`. One verb, so
  there is no `ls` versus `find` split within a noun. `find` remains for "what kind of thing is this?".
- Same formats and exit codes as the other verbs.
- `type ls` without `--app` or `--system` is an error that says so, rather than dumping thousands of rows.

Filters. `ls` and `find` take the same names. A field a noun does not have is rejected, not ignored.

| Filter | `system` | `app` | `owner` | `type` |
| --- | :-: | :-: | :-: | :-: |
| `--system` | | yes | yes | yes |
| `--owner` | yes | yes | | yes |
| `--lifecycle` | | yes | | yes |
| `--tier` | | yes | | yes |
| `--kind` (app kind) | | yes | | |
| `--tech` | | yes | | |
| `--app` | | | | yes |

- Different filters combine with AND. A repeated filter is OR within its field (`--lifecycle deprecated --lifecycle experimental`).
- For `type`, `--owner`, `--lifecycle` and `--tier` come from its app.
- Not checked: how the PoC index stores lifecycle, tier and kind for types. Confirm before building.

```
$ haya app ls --system Billing

FraudCheck    Billing team   Scores orders for fraud risk
FraudModel    Billing team   Machine learning model behind the fraud score
PaymentsApi   Billing team   Accepts payment requests
...
```

(Mock-up. Owners shown are illustrative except `FraudCheck`.)

### Rolled-up relationships (`system` and `owner`)

`uses` and `used-by` on a system or owner aggregate the edges of its apps. The default shows the aggregate with an edge
count, and `--expand` lists the underlying app edges:

```
$ haya system used-by Billing

Billing
├── Ordering   3 edges
└── Shipping   1 edge

$ haya system used-by Billing --expand

Billing
├── Ordering
│   ├── BasketApi -> FraudCheck   "Score order"   HTTPS
│   └── ...
```

(Mock-up.) An edge inside the system or owner itself is not shown.

## Name resolution

One rule for every verb that takes `<name>`, implemented once as a pure function in `Haya.Core` (it compiles under Fable,
so the TS side gets it for free):

1. A full id (`app:billing_payments_api`, `t:Shop.Billing...`) matches exactly. This keeps ids usable in scripts.
2. The noun fixes the kind, so only entities of that kind are candidates. `haya type show` is the only noun with several
   tiers. Otherwise compare case-insensitively with the name, in this order: exact name, then (types only) a suffix of the
   FQN (`CheckoutHandler`), then a prefix.
3. `System/App` qualifies a name that exists in two systems (`Billing/PaymentsApi`).
4. One match wins. Several matches at the same tier is an error that lists them with the qualified form to copy. It never
   guesses.
5. No match suggests the closest names of the same kind (fuzzy, see below). If the name is an exact match for another
   kind, say so: `No app 'Billing'. There is a system 'Billing': haya system show Billing`.

```
$ haya app show Gateway
Ambiguous: 'Gateway' matches 2 apps. Use one of:
  Billing/Gateway
  Shipping/Gateway
```

(Mock-up. The names are illustrative.)

### Fuzzy matching

The rules above are strict on purpose. `impact` is the high-stakes verb: if `haya app impact paymnts` quietly resolved to the
wrong app, the answer would look authoritative and be about the wrong thing. Fuzzy matching is added in three places, and
only the third changes what gets answered.

1. **Suggestions are always fuzzy.** When nothing matches, "Did you mean" ranks candidates by edit distance, subsequence and
   token overlap, within the noun's kind. This fixes the PoC's suggestions, where `app:PaymentsApi` offered a
   list of types.
2. **`find` tolerates typos by default, with no flag.** Search is approximate by nature, and a typo-tolerant search that
   needs `--fuzzy` would be odd. Checked against a PoC index of the sample data (an older, 541-entity build): a prefix
   already works (`find pay` returns `PaymentGateway` and `PaymentsApi`), but a typo (`find paymnt`) and a name that does
   not exist (`find PaymentService`) both return "No matches". Not checked: whether Ferret can tolerate typos itself. It
   may have to be done outside Ferret. Hybrid mode (ADR023) covers a different gap, vocabulary mismatch.
3. **`--fuzzy` on the resolving verbs is opt-in.** With no exact tier matching, `--fuzzy` accepts the best fuzzy candidate only
   when it clears a margin over the runner-up. The resolution is stated in the answer: `Resolved 'paymnts' to
   Billing/PaymentsApi`, on stderr in text format and in the answer body in compact format and as
   `"resolved": { "input": ..., "id": ... }` in JSON. Without a clear winner it fails with the candidates as today (exit 2).
   The scoring and margin are tuned on the sample data and are not specified here.

#### Why this may matter more for agents than for people

- The PoC results show an agent's first move is `find` to turn a name into an id, then `get` or `impact` by id. Resolving
  names directly removes that call, and agent cost follows the number of calls (finding 8 in the results doc).
- Agents write names the way the question phrased them, such as `PaymentService` for `PaymentsApi`. A failed resolve costs
  a retry call.
- The risk is also higher for agents: an agent that gets a confident answer about the wrong app rarely notices.

So an agent-oriented default would not be plain auto-accept. It would be accept-with-margin and an in-band `Resolved ...`
line. This is a hypothesis for the evals, not a decision:

| Arm | Resolver | Measure |
| --- | --- | --- |
| strict | exact tiers only, ambiguity and no-match list candidates | accuracy, calls, cost |
| fuzzy-announce | `--fuzzy` on, in-band `Resolved ...` line | accuracy, calls, cost |

Add a few tasks whose question uses a loose or misspelled name. A wrong-app answer counts as a failure, so a gain in calls
does not pay for a loss in accuracy. Whether `--format auto` should turn `--fuzzy` on for compact output depends on the
result (open question 8).

## Output

### Text (the human default)

- Names, not ids. Ids appear only with `--ids`.
- Aligned columns, sections with short headings. Colour only on a TTY, never when `NO_COLOR` is set or `--no-color` is given.
- Source locations (`file:line`) for types, because a person will click them. Not for apps and systems.
- No index header. A one-line note on stderr when the index is older than the sources, or was just rebuilt.

```
$ haya find fraud

Apps
  FraudCheck   Billing   Scores orders for fraud risk
  FraudModel   Billing   Machine learning model behind the fraud score

Types (top 5 of 89; haya type ls --system Billing for all)
  FraudSettings   Billing/FraudCheck   src/Billing/FraudCheck/FraudSettings.cs:12
  ...
```

```
$ haya app show FraudCheck

FraudCheck  ·  app in Billing
Scores orders for fraud risk

Owner       Billing team
Repository  shop/fraudcheck
Tech        Node.js

Used by (1)
  BasketApi (Ordering)   "Score order"   HTTPS
Uses (0)
Types       14   (haya type ls --app Billing/FraudCheck)
```

```
$ haya app used-by FraudCheck

FraudCheck
└── BasketApi (Ordering)   "Score order"   HTTPS
```

```
$ haya app impact FraudCheck

If FraudCheck goes down: 1 app, 1 team affected

  BasketApi   Ordering team   directly   needs FraudCheck "Score order"

Teams: Ordering team (BasketApi)
```

The facts in these blocks match the PoC's current answers. Only the layout changes.

### Compact (agents and pipes)

The PoC's current format is kept, because it is the one the evals measured: one line per hit, ids included,
`<- collaborates ...` lines, the `haya index · ...` header. It is selected with `--format compact`. Whether `auto` picks it
(see below) is an open question.

### JSON

`--json` is the stable machine contract. It carries ids and names and none of the layout. A sketch for `show`:

```json
{
  "id": "app:billing_fraud_check",
  "kind": "app",
  "name": "FraudCheck",
  "system": { "id": "sys:billing", "name": "Billing" },
  "description": "Scores orders for fraud risk",
  "owner": "Billing team",
  "repository": "shop/fraudcheck",
  "tech": "Node.js",
  "usedBy": [
    { "id": "app:ordering_basket_api", "name": "BasketApi", "label": "Score order", "protocol": "HTTPS" }
  ],
  "uses": []
}
```

The JSON schema is versioned (`"schema": 1`) and documented in `docs/reference/`.

### Exit codes

| Code | Meaning |
| --- | --- |
| 0 | answered, including "no results" for `find` |
| 1 | usage error, unreadable input, internal error |
| 2 | a name did not resolve, or resolved ambiguously (`show`, `uses`, `used-by`, `impact`) |

## Index lifecycle

Today a person must know to run `haya index <sln>` first. Proposed:

- The first query with no index builds one from the first of: `--input`, `index.inputs` in config, or the single `*.sln` in
  the current directory. It says so on stderr ("Indexing Billing.sln ... 6 s, 997 entities"). Several solutions, or none,
  fail with "run `haya index <sln>...`" as today.
- Staleness is checked by comparing the index time with the newest input file's time. A stale index prints one stderr line
  (`index is older than Billing.sln; --refresh to rebuild`) and still answers. It never rebuilds on its own after the first
  build.
- `haya index` stays for the explicit case and for CI. It prints the one summary line it prints today.
- `.haya/index/` stays gitignored.

## Completion

Verbs, flags and enum values (`--kind app|system|type`) are static in the generated script. Entity names are dynamic: on
Tab the shell runs the program, the program prints candidates, and the shell shows them. This is what removes most of the
cost of typing names, and it reduces the need for `--fuzzy`. It can wait for a second release.

### Mechanism: Flap

[Flap](https://github.com/dburriss/flap) is a clap-style CLI parser for F# that is reflection-free, Native AOT and Fable
compatible. Its [dynamic completions](https://github.com/dburriss/flap/blob/main/docs/how-to/dynamic-completions.md) work
like this (read from Flap's docs, not yet tried in Haya):

- `Arg.completerValues f` attaches a function from the text typed so far to the values to suggest. `Arg.completer` returns
  `Candidate` values with a description, which Zsh, Fish, PowerShell and Nushell show beside the value. Haya would put the
  app's description there.
- The shell sets `HAYA_COMPLETE=<shell>` and runs the program, for example `HAYA_COMPLETE=bash haya app show pr`. `Command.parse`
  answers it, so there is no hidden `__complete` command. It can be tested by hand without a shell.
- The completer does its own filtering, so it must filter on the prefix (and could filter on subsequence).
- Only arguments with a completer make the shell run the program. Fixed values, flags and subcommands are still
  completed by the script.
- With Argu, the fallback is a hand-written script and a hidden `haya __complete <verb> <prefix>` handled first in
  `Program.fs`.

### Latency

The program starts on every Tab press for a name. Flap's docs measure about 12 ms as a Native AOT binary and about 32 ms
through `dotnet app.dll`, on one machine with a tiny app. That is lower than the 100 to 300 ms I first assumed for a .NET
tool, but Haya is not a tiny app and the number needs measuring on `haya`. Tab starts to feel slow past about 100 ms.

- Roslyn and MSBuild rule out Native AOT for `haya` as a whole. A query-only binary that reads the index could be AOT. That
  is a packaging decision for later.
- Answer the completion request before Roslyn, MSBuild or any index decoding load.
- `haya index` writes a small `names.txt` beside `index.json`. The completer reads it and never decodes the index.
- No index means no candidates and no output. Completion never triggers the implicit first build.
- Quote names with spaces (`"Billing team"`) and the `System/App` form per shell. Flap notes that Nushell splits on single
  spaces, so a quoted name with a space can confuse it.
- If cold start is too slow, the script can read `names.txt` itself in shell and skip the binary.

## Relationship to the MCP server

- Shared, not duplicated: query logic and result types in `Haya.Core/Index.fs`, plus the new name resolver. Both front ends
  call these. Neither re-implements a query.
- The MCP tools take names too and use the same resolver. On an ambiguous or missing name they return structured
  candidates, not prose. Whether they accept fuzzy matches is decided by the strict-versus-fuzzy eval arms above.
- Separate on purpose: output. The CLI owns text and the human layout. The MCP server owns its tool descriptions, input
  schemas and result shapes, which the spike will tune with the evals.
- The eval arms call the PoC's `haya query ...` strings. They stay on the PoC branch unchanged, so existing results remain
  reproducible. After this redesign lands, the `cli` arms need a mapping to the new verbs or get retired in favour of the
  MCP arm.

## File changes (on `main`)

| File | Change |
| --- | --- |
| `src/Haya.Core/Resolve.fs` (new) | name resolution per kind: tiers, qualified names, candidates, fuzzy scoring and margin. Pure, Fable-safe. |
| `src/Haya.Core/Index.fs` | take from the PoC unchanged where possible. Add the result records the JSON encoder needs, and the owner and system roll-ups. |
| `src/Haya.Core/QueryText.fs` (new) | text and compact renderers over the result records, no ANSI. Pure. |
| `src/Haya.Tool/Cli.fs` | replace `QueryArgs` with the nouns `System`, `App`, `Owner`, `Type` (each a subcommand group of `Ls`, `Show`, `Uses`, `UsedBy`, plus `Impact` on `System` and `App`) and top-level `Find`. Keep `Index`. Remove `Query`. |
| `src/Haya.Tool/Commands/Query.fs` (new) | split from `Cli.fs`: load the index, resolve, run, pick the format, set the exit code. |
| `src/Haya.Tool/IndexStore.fs` | take from the PoC. Add the stale check, the implicit first build, and `names.txt` for completion. |
| `src/Haya.Tool/Completions.fs` (new) | the name completer over `names.txt`. With Flap this is a function passed to `Arg.completerValues`. With Argu it is a hand-written script generator and `__complete`. |
| `docs/reference/cli-query.md`, `docs/how-to/explore-architecture.md` (new) | reference by verb and flag, a how-to for the "who is affected" question |
| `docs/adr/ADR0nn-query-cli.md` (new) | records the noun-verb grammar, name resolution and format selection |
| `CHANGELOG.md` | new commands and the removal of `haya query` |
| `tests/Haya.Core.Tests/ResolveTests.fs`, `QueryTextTests.fs` (new) | resolution tiers and ambiguity, golden renderings on the sample solution |

TypeScript parity: `Haya.Bun` has no index yet. The index, resolver and renderers live in `Haya.Core`, so wiring the five
nouns into the Bun CLI is a small follow-up. Track it as a gap on landing and do not block on it.

## Decisions

Settled in review, in addition to the grammar in [Command shape](#command-shape).

- **`--format auto` picks compact when stdout is not a TTY.** Agents get the measured format with no flag. `--format text`
  overrides it, and `--json` is unaffected.
- **`find` lists the top 5 types after the apps**, with a `(N more, haya type ls ...)` line. This puts "where is class X" on
  the first screen without letting types drown apps.
- **`type show` prints full detail**: responsibilities, collaborators, members, both dependency lists and `file:line`.
- **The graph JSON key `dependsOn` is renamed to `uses`**, so the CLI verb, the query JSON and the graph schema share one
  vocabulary (`uses` / `usedBy`). This is a breaking change to the graph schema (ADR018): bump the graph and describe schema
  versions, and update Fable output, the viewer (`src/Haya.Viewer`, then `bun run gen`), the TS and .NET parity outputs and
  the docs. Land it as its own change before the query CLI, and record it in a new ADR that supersedes the key name in ADR018.

- **Parser: migrate to Flap first, as its own change**, before the query CLI. All commands move over from Argu, so the
  query work carries no parser churn and gets dynamic name completion and did-you-mean from Flap. Flap is beta
  (`--prerelease`), so pin the version.
- **Index inputs:** the implicit first build uses, in order, `--input`, a new `index.inputs` config key, then the single
  `*.sln` in the current directory. Several or none fails with "run `haya index <sln>...`".
- **Fuzzy name matching is deferred** until Ferret has better fuzzy features. Until then every verb is strict, `--fuzzy` is
  not built, and a miss prints fuzzy-ranked suggestions only. Compact output does not imply fuzzy. The strict-versus-fuzzy
  eval arms wait for the same thing.
- **`owner` is derived for v1.** `owner show` prints the systems and apps owned, counts grouped by lifecycle and by tier
  value (not summed), and the `uses` / `used-by` roll-ups. No owner metadata or new attributes.

## Open questions

1. **Help grouping.** Resolved: Flap cannot group subcommands, so `haya --help` uses `Command.afterHelp` text (ADR021).

## Out of scope

- The MCP tool surface and result shapes, which the spike decides.
- Interactive modes (a TUI, `--watch`).
- Changing what the index holds (lifecycle, tier and kind in the search documents). That is an index improvement, tracked
  in the results doc's improvement notes.
