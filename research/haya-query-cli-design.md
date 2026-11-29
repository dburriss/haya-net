# Haya query CLI for humans: design proposal

Status: proposal, nothing implemented. Written on `poc/agent-code-context`, to be built on `main`.
Context: [agent-code-context.md](agent-code-context.md), [agent-code-context-results.md](agent-code-context-results.md),
ADR021 (the PoC index and `haya query`).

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
- **Apps and systems first.** Types are the detail level, not the default. Ask for them explicitly.
- **Verbs match questions.** `uses`, `used-by`, `impact`, `show`, `find`. No graph terms in the default surface.
- **Readable by default, parseable on request.** Text for people, `--json` for scripts, one compact format for agents.
- **Quiet on success.** Anything that is not the answer goes to stderr, and only when it matters.
- **No C4 jargon.** Say app and system, never container (the project's naming rule).
- **Beta: break freely.** No `query` aliases or shims. The old shape is removed outright.

## Command shape

Six verbs at the top level, next to the generators. `index` stays.

```
haya index [<sln|describe file>...]      build or refresh the index (also happens implicitly, see below)
haya ls [apps|systems|types]             browse: list entities, filtered; apps and systems by default
haya find <terms...>                     search systems and apps; --types adds types
haya show <name>                         one entity: owner, links, responsibilities
haya uses <name>                         what it depends on (outbound), as a tree
haya used-by <name>                      what depends on it (inbound), as a tree
haya impact <name>                       what is affected if it goes down, and why
```

| Today | Proposed | Notes |
| --- | --- | --- |
| `query find <terms>` | `find <terms>` | apps and systems by default; `--types` / `--all` widen |
| `query find --kind app --system X` (browsing) | `ls apps --system X` | new, see [Browsing](#browsing-ls) |
| `query get <id>` | `show <name>` | `--full` stays |
| `query neighbours <id> --direction out` | `uses <name>` | |
| `query neighbours <id> --direction in` | `used-by <name>` | |
| `query neighbours <id> --direction both` | `uses` plus `used-by`, or `show` | `show` already lists both sides |
| `query impact <id>` | `impact <name>` | `--through-events` stays |
| `query <x> --refresh --input --index` | same flags on every verb | unchanged meaning |

Shared flags on every verb: `--format auto|text|compact|json` (see below), `--json` as shorthand for `--format json`,
`--index <dir>`, `--input <path>`, `--refresh`, `--no-color`. On the verbs that take a `<name>`: `--fuzzy`
(see [Fuzzy matching](#fuzzy-matching)).

Verb-specific flags keep their PoC meaning: `find --kind --system --owner --lifecycle --limit --offset`,
`uses|used-by --depth 1|2 --edges kinds`, `impact --through-events`.

Top level versus a `query` group is the main structural choice. See [Open questions](#open-questions) and, for a
different grammar altogether, [Alternative: noun-verb](#alternative-noun-verb-haya-app-ls).

### Browsing (`ls`)

The PoC has no way to browse. `find` needs terms or a filter, so "what apps are in Billing?" is
`find --kind app --system Billing`, which a person will not guess. `ls` is the answer to "show me what exists":

```
haya ls [apps|systems|types] [--system X] [--owner Y] [--lifecycle Z] [--limit N --offset N]
```

- With no noun it lists systems and apps together, grouped by system. `types` must be asked for, and needs `--system`
  (or an app name) to avoid dumping thousands of rows.
- It takes the same filters as `find`, and takes no terms. `find` ranks by words, `ls` filters and sorts by name.
- Same formats and exit codes as the other verbs.

```
$ haya ls --system Billing

Billing
  FraudCheck       Billing team   Scores orders for fraud risk
  FraudModel       Billing team   Machine learning model behind the fraud score
  PaymentsApi      Billing team   Accepts payment requests
  ...
```

(Mock-up. Owners shown are illustrative except `FraudCheck`.)

## Alternative: noun-verb (`haya app ls`)

The other common grammar is `haya <noun> <verb>`, as in `kubectl get pods`, `docker container ls` and `gh pr list`.
For Haya it would look like this:

```
haya app ls [--system X] [--owner Y]       haya system ls            haya type ls --app X
haya app show <name>                       haya system show <name>   haya type show <name>
haya app uses <name>                       haya app used-by <name>   haya app impact <name>
haya find <terms...>                       cross-kind search stays a top-level verb
```

A hybrid is the realistic form of it: nouns for browsing and inspecting, a top-level `find` because search crosses kinds,
and the relationship verbs hung off `app` (impact and dependencies are app-level, ADR021).

### Side by side

| Question | Verb-first (proposed) | Noun-verb (hybrid) |
| --- | --- | --- |
| What apps does Billing have? | `haya ls --system Billing` | `haya app ls --system Billing` |
| Tell me about FraudCheck | `haya show FraudCheck` | `haya app show FraudCheck` |
| Who calls FraudCheck? | `haya used-by FraudCheck` | `haya app used-by FraudCheck` |
| What breaks if it goes down? | `haya impact FraudCheck` | `haya app impact FraudCheck` |
| Where is `CheckoutHandler`? | `haya show CheckoutHandler` (resolver finds the type) | `haya type show CheckoutHandler` |
| What does Billing team own? | `haya ls --owner "Billing team"` | `haya team show "Billing team"` (new noun) |
| Search by words | `haya find fraud` | `haya find fraud` |

### Trade-offs

| | Verb-first | Noun-verb |
| --- | --- | --- |
| Fits the questions | Strong. The common questions are relationships (`impact`, `used-by`) that cross kinds | Weaker. Relationship verbs only make sense on `app`, so each noun gets a different verb set |
| Typing | Two words for the main case | Three words for the main case |
| Discoverability | `haya --help` lists six verbs, mixed with the generators | `haya app --help` lists what an app can do; the top level lists nouns |
| Types | A resolver tier and a `--types` flag | A separate `type` noun, so apps never drown in them |
| Consistency with the repo | Matches `crc`, `describe`, `diagram`, `backstage`, `datadog` | Mixes nouns with those verbs in one `--help` |
| Name resolution | The person need not know a thing's kind | The person says the kind up front, which the resolver otherwise removes |
| Growth | Fine up to a handful of verbs. Past that the top level gets crowded | Scales to more kinds (`team`, `event`, `person`) without crowding |
| Muscle memory | Closest to `git`-style verbs | Closest to `kubectl` and `docker` |

### What would decide it

- **More kinds coming?** If teams (owners), events or people become first-class things you query, noun-verb earns its keep.
  `haya team show Billing` is a natural question that the verb-first set answers only through `ls --owner`.
- **Who types it?** Developers who live in `kubectl` and `docker` will guess `haya app ls`. Developers who think
  "what breaks?" will guess `haya impact X`.
- **The cost of being wrong is low either way.** Both sit on the same core and the same resolver. Only `Cli.fs` and the help
  text differ, and the product is in beta.

Current recommendation: verb-first, with `ls` added, because the surface is small and the questions are relationships.
Revisit if a second or third queryable kind (teams first) is planned.

## Name resolution

One rule for every verb that takes `<name>`, implemented once as a pure function in `Haya.Core` (it compiles under Fable,
so the TS side gets it for free):

1. A full id (`app:billing_payments_api`, `t:Shop.Billing...`) matches exactly. This keeps ids usable in scripts.
2. Otherwise compare case-insensitively with the name, in this order: exact name of a **system or app**, then exact name of a
   type, then a suffix of a type FQN (`CheckoutHandler`), then a prefix.
3. `System/App` qualifies a name that exists in two systems (`Billing/PaymentsApi`).
4. One match wins. Several matches at the same tier is an error that lists them, apps first, with the qualified form to
   copy. It never guesses.
5. No match suggests the closest names (fuzzy, see below), apps and systems before types.

```
$ haya show Gateway
Ambiguous: 'Gateway' matches 3 entities. Use one of:
  Billing/PaymentGateway     app
  Shipping/CarrierGateway    app
  Billing/PaymentGateway.Gateway  type in PaymentGateway
```

(Mock-up. The names are illustrative.)

### Fuzzy matching

The rules above are strict on purpose. `impact` is the high-stakes verb: if `haya impact paymnts` quietly resolved to the
wrong app, the answer would look authoritative and be about the wrong thing. Fuzzy matching is added in three places, and
only the third changes what gets answered.

1. **Suggestions are always fuzzy.** When nothing matches, "Did you mean" ranks candidates by edit distance, subsequence and
   token overlap, with apps and systems before types. This fixes the PoC's suggestions, where `app:PaymentsApi` offered a
   list of types.
2. **`find` tolerates typos by default, with no flag.** Search is approximate by nature, and a typo-tolerant search that
   needs `--fuzzy` would be odd. Checked against a PoC index of the sample data (an older, 541-entity build): a prefix
   already works (`find pay` returns `PaymentGateway` and `PaymentsApi`), but a typo (`find paymnt`) and a name that does
   not exist (`find PaymentService`) both return "No matches". Not checked: whether Ferret can tolerate typos itself. It
   may have to be done outside Ferret. Hybrid mode (ADR021) covers a different gap, vocabulary mismatch.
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

Types (89, showing none; --types to list, or narrow with --system / --kind)
```

```
$ haya show FraudCheck

FraudCheck  ·  app in Billing
Scores orders for fraud risk

Owner       Billing team
Repository  shop/fraudcheck
Tech        Node.js

Used by (1)
  BasketApi (Ordering)   "Score order"   HTTPS
Uses (0)
Types       14   (haya find --types --system Billing/FraudCheck)
```

```
$ haya used-by FraudCheck

FraudCheck
└── BasketApi (Ordering)   "Score order"   HTTPS
```

```
$ haya impact FraudCheck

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
- The shell sets `HAYA_COMPLETE=<shell>` and runs the program, for example `HAYA_COMPLETE=bash haya show pr`. `Command.parse`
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
| `src/Haya.Core/Resolve.fs` (new) | name resolution: tiers, qualified names, candidates, fuzzy scoring and margin. Pure, Fable-safe. |
| `src/Haya.Core/Index.fs` | take from the PoC unchanged where possible. Add the result records the JSON encoder needs. |
| `src/Haya.Core/QueryText.fs` (new) | text and compact renderers over the result records, no ANSI. Pure. |
| `src/Haya.Tool/Cli.fs` | replace `QueryArgs` with `Ls`, `Find`, `Show`, `Uses`, `UsedBy`, `Impact` at the top level. Keep `Index`. Remove `Query`. |
| `src/Haya.Tool/Commands/Query.fs` (new) | split from `Cli.fs`: load the index, resolve, run, pick the format, set the exit code. |
| `src/Haya.Tool/IndexStore.fs` | take from the PoC. Add the stale check, the implicit first build, and `names.txt` for completion. |
| `src/Haya.Tool/Completions.fs` (new) | the name completer over `names.txt`. With Flap this is a function passed to `Arg.completerValues`. With Argu it is a hand-written script generator and `__complete`. |
| `docs/reference/cli-query.md`, `docs/how-to/explore-architecture.md` (new) | reference by verb and flag, a how-to for the "who is affected" question |
| `docs/adr/ADR0nn-query-cli.md` (new) | records the verb set, name resolution and format selection |
| `CHANGELOG.md` | new commands and the removal of `haya query` |
| `tests/Haya.Core.Tests/ResolveTests.fs`, `QueryTextTests.fs` (new) | resolution tiers and ambiguity, golden renderings on the sample solution |

TypeScript parity: `Haya.Bun` has no index yet. The index, resolver and renderers live in `Haya.Core`, so wiring the five
verbs into the Bun CLI is a small follow-up. Track it as a gap on landing and do not block on it.

## Open questions

1. **Verbs, a `haya query <verb>` group, or noun-verb?** Top-level verbs are shorter and match how people think
   ("haya impact X"). The cost is that `haya --help` mixes generators (`crc`, `diagram`, ...) with questions.
   Recommendation: top level, and group the help text under "Generate" and "Explore". That means a hand-written help
   preamble with Argu, or `Command.beforeHelp` / `Command.afterHelp` with Flap (its `Arg.helpHeading` groups options, not
   subcommands, and grouped subcommand help is unconfirmed). Noun-verb is the main alternative, see
   [Alternative: noun-verb](#alternative-noun-verb-haya-app-ls). Decide it by whether teams or other kinds are coming.
2. **Does `--format auto` choose compact when stdout is not a TTY?** That makes agents get the measured format with no
   flag, at the price of behaviour that changes in a pipe. `git` and `ls` do the same, but a human piping to `less` or
   `grep` would get compact lines. Recommendation: yes for `auto`, and document `--format text` as the override.
3. **Should `find` ever show types by default?** The proposal hides them. Check this against how people search: if the most
   common question is "where is class X", types should rank in the first screen. A middle path is apps and systems first,
   then the top 5 types.
4. **`show` for a type.** Today `get` lists responsibilities, collaborators and neighbours. Decide whether `show` on a type
   keeps all of that or links out to `uses` and `used-by`.
5. **Verb names.** `uses` and `used-by` read well but may confuse beside the `collaborates` and `dependsOn` terms in
   `Attributes.md`. `deps` and `rdeps` are shorter and more familiar to developers. This is a taste call.
6. **Config.** `index.path` exists. Add `index.inputs` so the implicit first build works with several solutions.
7. **Argu or Flap?** The design does not depend on the parser, so decide it separately. Flap gives built-in dynamic
   completions (see Completion), did-you-mean suggestions, and a reflection-free, Fable-compatible command definition that
   `Haya.Bun` could share for TypeScript parity. The costs: all commands move over from Argu, and Flap is beta
   (`--prerelease`). If it goes ahead, migrating first as its own change keeps this CLI work free of parser churn.
8. **Should compact output imply `--fuzzy`?** If the strict-versus-fuzzy arms show fewer calls with no loss of accuracy,
   `--format auto` choosing compact could also turn fuzzy accept-with-margin on. If accuracy drops, keep it strict and
   rely on the candidate list.

## Out of scope

- The MCP tool surface and result shapes, which the spike decides.
- Interactive modes (a TUI, `--watch`).
- Changing what the index holds (lifecycle, tier and kind in the search documents). That is an index improvement, tracked
  in the results doc's improvement notes.
