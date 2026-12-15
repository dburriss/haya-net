# Agent code-context evals

Does a coding agent answer code and architecture questions better, or cheaper, when it has Haya's explore commands
(`haya find`, `haya app impact`, ...)? This harness runs headless Claude Code over a fixed task set in three difficulty
tiers (easy, medium, hard) and compares accuracy, cost, tokens, turns and tool calls per arm and per tier. The arms are
`bare` (no annotations), `baseline` (annotated code, no tooling) and `cli` (plus the haya CLI); `static` and `codegraph` are
optional comparison arms. The point of the tiers is to see *where* each arm breaks down, so that a later change (an MCP
server, new search) can be shown to help or hurt. Background: `research/agent-code-context.md` (Evaluation),
`research/agent-tool-use-and-cli-vs-mcp.md`, ADR023 and ADR024.

Results of the tier baseline, what went wrong while building it, and the open items are in
[`research/eval-tiers-results.md`](../research/eval-tiers-results.md). The corrected result files are archived in
`results-archive/` (`results.jsonl` per run; `results/` itself is git-ignored).
The `mcp` arm against `cli` (Haiku, 70 tasks, no clear benefit) is in
[`research/mcp-vs-cli-results.md`](../research/mcp-vs-cli-results.md).

## Layout

| Path | What |
| --- | --- |
| `sample-data/` | The C# organisation the agent works on (50 apps, 9 systems) and its planted facts (`FACTS.md` per system, including the "Hard-tier facts" sections). Not edited by the harness. See its README for the rules on adding to it. `examples/org-explorer/describe/*` is generated from it (`examples/org-explorer/generate-describe.sh`); the answers of `arch-check.ts` and `blast-check.ts` and `run.ts --validate` were identical before and after the describe files were first generated from the code, but the code the agents read gained annotations (tags, collaborator `Responsibilities`, `[System]`, users) and two shared projects, so results from before that change are not directly comparable. |
| `tasks.yaml` | The **easy** tier, 41 tasks: 15 `localization` (from `FACTS.md`, 11 with vocabulary mismatch) and 26 `system` (ownership, impact, routing, `via` chains, 6 `blast` and 4 `blast-events` tasks, derived from `examples/org-explorer/describe/*`). Unchanged since the first runs so old results stay comparable. |
| `tasks-arch-medium.yaml`, `tasks-arch-hard.yaml` | Architecture questions (M01-M08, H01-H32). Ground truth is the describe files; checked by `arch-check.ts`. |
| `tasks-code-medium.yaml`, `tasks-code-hard.yaml` | Code and cross-layer questions (MC01-MC08, HC01-HC22), with `kind: code`. Ground truth is the sample code; checked by `code-check.ts`. |
| `blast-check.ts` | Independent computation of the blast radius from the describe files (no Haya code); `--validate` cross-checks every blast task with it. Run it directly to print both readings for every app. |
| `arch-check.ts` | Recomputes the expected answer of every architecture task from `examples/org-explorer/describe/*` (no Haya code, one solver per task id). `--validate` exits 1 on any mismatch; no flag prints the computed answers; `--solve` prints every solver. |
| `code-check.ts` | Checks every code task's `expect` against the sample code (file exists, symbol declared, value present, decoys and overrides really behave as the task says) and that the architecture is untouched. `--validate`, `--answers`, `--arch` (also runs `sample-data/check.ts`). |
| `strip-haya.ts` | Removes Haya attributes from a directory (the `bare` arm). |
| `retrieval.ts` | Offline retrieval check, no agent and no cost: does `haya find` (lexical and hybrid cache) and `ferret` rank the target in the top 5? See "Offline retrieval check". |
| `arms/<arm>/CLAUDE.md` | The memory file each arm gets. |
| `run.ts` | The runner (Bun, no dependencies). |
| `compare.ts` | Paired comparison of two arms (default `cli` vs `mcp`) from two `results.jsonl` files or run dirs: per model and tier, mean and median of accuracy, cost, turns, tokens, output tokens, tool calls, tool errors and duration with delta %, the share of runs with at most 2 haya calls, bootstrap 95% CIs (fixed seed, 2000 resamples over tasks) for the cost and turns delta, the 5 biggest movers each way, and the Go verdict. `bun evals/compare.ts <a> <b> [--a cli] [--b mcp] [--tier hard]`; `--selftest` checks it on synthetic rows. |
| `results/<timestamp>/` | `results.jsonl`, `summary.md`, `raw/*.jsonl` (full stream per run), `_cache/`. Git-ignored. |

## Tasks and scoring

A task has `id`, `kind` (`localization`, `system` or, in the code tiers, `code`), `target`, `prompt` (the question only), `format` and `expect`. Optional
fields: `fact` (a row of `FACTS.md`), `subtype`, `tags`, `derive` (how an `apps` answer is recomputed) and `root` (the app that goes
down in a blast task). The `expect` shape depends on the format (see the table below).

`run.ts` appends the same sentence to every prompt for every arm: "Finish with exactly one final line in this format:" followed by
the format's answer template (and a short hint for `apps` and `location`). Only the last line that starts with `ANSWER:` is
scored; prose is ignored and markdown around the line is stripped. Prompts never mention Haya. The blast prompts are
byte-identical to the first blast runs (their SHA-256 hashes are frozen in `run.ts`, and `--validate` checks them), so those
results stay comparable.

| format | tasks | ANSWER line | correct | partial |
| --- | --- | --- | --- | --- |
| `location` | L01-L15 | `ANSWER: file=<path> \| symbol=<Class.Member>` | path equals `expect.file` or ends with `/` plus it, and the class matches; the member is optional | (file + class + member) / 3, where the member counts when it is one of `expect.members` |
| `app-team` | S01, S02, S10, S12 | `ANSWER: app=<app> \| team=<team>` | both fields equal | fields right / 2 |
| `app-external` | S11 | `ANSWER: app=<app> \| external=<system>` | both fields equal | fields right / 2 |
| `apps` | S03-S09, S16 | `ANSWER: apps=<comma-separated app names, or none>` | the same set of apps | Jaccard of the two sets |
| `chain` | S13-S15 | `ANSWER: chain=<Start> > <A> > ... > <End>` | the same sequence, both ends included | longest common subsequence / length of the longer chain |
| `blast` | S17-S26 | `ANSWER: apps=... \| teams=... \| counts=<apps>,<teams>` | the apps set and the teams set are equal, and both counts equal the expected counts and the sizes of the listed sets; listing the root fails | Jaccard over the apps |

`partial` is graded credit (0 to 1) for the parts that are right. It is averaged per arm in `summary.md`, and it never decides
`correct`: a blast answer with every app right and the teams wrong has partial 1 and is still incorrect.

Normalisation (applied before comparing):

- Names (class, external system, chain element, member): trimmed, backticks and `*` removed, a trailing `()` dropped, compared
  case-insensitively. `Class::Member`, `Class.Member` and `Class.Member()` all name the same member; a bare class is fine.
- Apps in `apps`, `app-team` and `app-external`: the app name (case-insensitive) or its index id, such as
  `app:billing_payments_api` (the `app:` prefix and the leading system segment are dropped, and `_`, `-` and spaces are
  ignored). An unknown name is not mapped, so `PaymentsApiClient` is not `PaymentsApi`. In `blast`, apps are compared as
  trimmed lower-case names only, with no index ids.
- Teams: `Billing` equals `Billing team` (a trailing ` team` is dropped, case-insensitive).
- `none` in an `apps` answer is the empty set. An empty `apps=` value is a format failure.
- Paths: `./`, a leading `evals/sample-data/`, backslashes, and `:line`, `:line-line` or `#Lnn` suffixes are dropped.
- Chains: the separators `>`, `->` and `→` are equivalent.
- Keys are case-insensitive. A missing field is a format failure.

A missing or malformed line is `correct: false`, `partial: 0`, `format_ok: false`.

### Blast tasks

`system` tasks with `subtype: blast` or `blast-events` ask "if <App> goes down, how many apps and teams are affected?" They use
`format: blast`, with `root` and `expect: { apps, teams, counts: { apps, teams } }`. Two readings:

- `blast` (S17-S22), the dependency reading: an app is affected if it depends on the root directly or through other apps (calls
  it, publishes to it or reads from it). An app that only consumes events the root publishes does not count.
- `blast-events` (S23-S26), the event-chain reading: also count the apps that consume events or messages the root (or any
  affected app) publishes, and what depends on them. Only roots whose answer differs from the dependency reading are here
  (OrderService, and the apps that depend on it: OrdersDb, StockDb, StockReservation). The expected sets come from
  `haya app impact --through-events` and are cross-checked by `blast-check.ts`. Both follow `Interaction` ([ADR030](../docs/adr/ADR030-collaborator-interaction.md)):
  the sample data marks `OrderService`'s link to `OrderEvents` as `Publishes`, and six links as `Consumes` (`EventCollector`,
  `InvoiceWorker`, `OrderReadModel` and `ShipmentApi` from `OrderEvents`; `EventCollector` and `SearchIndexer` from `CatalogEvents`).
  `blast-check.ts` reads the `interaction` key of the describe files (it reads nothing else, no Haya code, no text).

Every blast prompt tells the agent not to list the root.

### Checks (`--validate`, `--selftest`)

`bun evals/run.ts --validate` runs no agent. It checks:

- `location`: `expect.file`, `class` and `members` against the `FACTS.md` row of `fact`, and against the sample code (the class is
  declared in the file and each member is mentioned there). A `FACTS.md` row that names the call site rather than the declaring
  file is noted, not failed.
- `app-team`, `app-external`: the owner and external system against the describe files.
- `apps`: `expect.apps` recomputed from the describe files using `derive` (`callers`, `consumers`, `callers-outside-system` or
  `lifecycle`).
- `blast`: apps, teams and counts recomputed by `blast-check.ts`, which does not use Haya code. A `blast-events` answer must differ
  from the dependency reading.
- `chain`: each class is declared in the start class's folder, and each link is mentioned in the previous class's file (or in the
  next one's).
- Every blast prompt hashes to its frozen value, and no prompt contains an `ANSWER:` instruction.

`bun evals/run.ts --selftest` runs hand-written answers through the strict scorer and the preview reader (below), for every
format, and checks the result.

## Tiers and the count and value formats

Every task has a `tier`: `easy`, `medium` or `hard`. `tasks.yaml` is the easy tier (`tier` defaults to `easy` there). The runner also loads
`tasks-arch-medium.yaml`, `tasks-arch-hard.yaml`, `tasks-code-medium.yaml` and `tasks-code-hard.yaml` when they exist; each task in those
sets `tier:` itself. Task ids must be unique across all files. `--tiers easy,medium,hard` (default all) filters tasks on top of `--tasks`.
Result rows carry `tier` (old rows without it are easy), and `summary.md` has "Accuracy per tier (strict)" and "Per arm and tier"
tables next to the per-kind ones.

| format | ANSWER line | expect | correct |
| --- | --- | --- | --- |
| `count` | `ANSWER: count=<integer>` | `{ count: N }` | digits only (anything else is a format failure) and equal to N |
| `value` | `ANSWER: value=<text>` | `{ value: "...", alt?: ["..."] }` | equal to `value` or any `alt` after normalising |

`value` normalisation: trim, backticks, quotes and `*` removed, lower case, whitespace collapsed. Numbers are equal when the numeric
parts are (`30` = `30.0`, `1,000` = `1000`) and their units are equal after aliasing (`s`/`sec`/`seconds`, `ms`, `min`/`minutes`,
`h`/`hours`, `MB`/`megabytes`, ...); a measurement unit is never assumed, so `30s` does not match an expect of `30`. A trailing word or phrase with no measurement unit (`items`, `invoices`, `euro cents`) is a count noun and is ignored, so `250 invoices` matches an expect of `250` or `250 items`. Other text must match exactly.
Partial is 1 or 0. `--validate` checks the shape of the expect and runs `arch-check.ts --validate` and `code-check.ts --validate` if present.

### What each tier tests

The easy tier is saturated: `baseline` and `cli` score about 100%, and `bare` fails only on facts that exist only in the
annotations (ownership, tier, lifecycle). That cannot show whether a change helps, so two harder tiers were added. Pilot
runs decide which tasks stay: a task that is 100% or 0% in every arm separates nothing and is dropped or reworked, and the
aim is roughly 30 to 80% per arm in the medium and hard tiers.

| tier | tasks | what makes it harder |
| --- | --- | --- |
| easy | 41, `tasks.yaml` | one lookup or one hop; names are greppable |
| medium | 16 (8 architecture, 8 code) | two hops or several combined conditions; answer sets up to about 6; one decoy (a person versus an app, a same-named type, an experimental app, a deprecated one) |
| hard, architecture | 32 | exhaustive or transitive answers (8 to 27 items); H23-H32 add wide filtered sets, owner x tier x lifecycle x system joins, set differences and intersections between apps or teams, counts with a stated "count once" convention, and team and system roll-ups (written before any MCP server existed); negation ("nothing depends on"); chokepoints; shortest and longest paths; counts over filtered sets; roll-ups across systems and teams |
| hard, code | 22 | cross-layer (find the app by an architecture fact, then the value in its code); same-named types in two apps; a production setting overriding the base setting and the code default; dead `[Obsolete]` code that is the better name match; a stale README that disagrees with the code; a rule enforced in two layers; a constant reached through several hops; HC13-HC22 start from an architecture fact Haya answers and then need exact multi-step reading in the app it names (arithmetic and unit conversion along a call chain, `>` against `>=`, first-match order, integer division, set and count over a table with near misses) |

### Keeping the tasks consistent with the data

There are three sources, and each task is checked against exactly one of them by a script that shares no code with Haya:

- **Architecture tasks** (`tasks-arch-*.yaml`): the answer is derived from `examples/org-explorer/describe/*` by `arch-check.ts`.
  `sample-data/check.ts` separately proves that the sample code matches those describe files (apps, the app block except `tech`,
  responsibilities, collaborators), so an agent reading the code reaches the same graph.
- **Answerable from Haya's data.** Every architecture task must be derivable from what Haya holds, even where no command exposes it yet.
  Prove it after changing tasks or data: build a cache (`haya cache build --cache <dir> <the 50 app .sln files>`) and run
  `bun evals/arch-check.ts --validate --from-cache <dir>`. The solvers then read the cache's `describe` apps instead of the
  describe files, and every answer must still match.
- **Haya's view of the code must match the code.** `bun evals/code-check.ts --validate --from-cache <dir>` checks that every type
  in the cache's type graph is declared at the file and line Haya gives, and for each code task that cites a `FACTS.md` row it
  reports whether Haya's data holds the type (and so the file) that contains the answer. An answer in config or a README is
  reported as a note, not a failure: the task is still fair because the type or app points the agent to it. New code tasks
  should be built the same way: Haya's data (a type, its file and line, a member) leads to the file or method, and the answer is
  in it.
- **Code tasks** (`tasks-code-*.yaml`): the answer is verified against the sample code by `code-check.ts`.
- **Easy tasks**: `run.ts --validate` against `FACTS.md`, the code and the describe files, with the blast prompts' SHA-256 hashes frozen.

`bun evals/run.ts --validate` runs all of them, and fails if any check fails. Run it after any change to the tasks or the
sample data. Rules that keep it true:

- **The describe files are not edited for the evals.** They belong to the org-explorer example. If they change, `arch-check.ts`
  and `blast-check.ts` will say which answers moved.
- **Additions to `sample-data` may not change the architecture.** Add only plain code, config and doc files inside existing
  apps. Do not touch a `[App]`, `[Responsibility]` or `[Collaborator]` attribute, a project, a solution or a dependency
  between apps. `code-check.ts` fails if a tracked `.cs` diff touches an attribute line, and `check.ts` must still pass for all
  nine systems. Record each planted fact in the system's `FACTS.md` under "Hard-tier facts".
- **Planted code is not called by anything, so a prompt must ask what the code declares or computes.** The new types never reference
  the annotated classes. A question that asserts runtime behaviour ("a request can cause", "the app offers", "a visitor is shown")
  is only fair if the planted code is the thing that governs that behaviour; otherwise say what is meant ("declares", "according to
  the retry budget", "listed in the production configuration"). Before planting a fact, grep the app's ORIGINAL code and config for a
  competing definition of the same concept. An audit of the 30 code tasks found original code contradicting the planted answer
  in HC12 (the real page limit is 48, not the planted 40), HC01, HC05 and HC11 (the original code makes one call, or builds the list
  per country), and ambiguous wording in HC10, HC04, HC09, HC14, HC20 and MC03; all were fixed by correcting the answer or by
  rewording. HC19 and MC04 have only weak competitors and were left as they are.
- **Say what an app is.** Haya shows two collaborators that have no entry of their own, `TaxEngine` and `LegacyErp`
  (`relationship: Internal`, system Ordering, no owner), as nodes next to real apps. A prompt whose answer changes when they are
  counted as apps must say they are not (H02, H11, H15, H17 do). `arch-check.ts --validate` enforces this: it recomputes every
  task with `DANGLING_AS_APPS=1` and fails if the answer changes and the prompt does not name them. The first Opus run found this
  the hard way: H17 was "wrong" in every arm with 128 (both nodes counted) or 123 (`LegacyErp` only) against an expected 122.
- **Technology is the exception.** For 16 apps the sample code says `.NET 10` where the describe files say Node.js, Next.js
  or React, because they describe the TypeScript twin (see `sample-data/README.md`). The code is the source of truth for
  technology, so `arch-check.ts` (describe only) must not be used for a technology question and no current task uses `tech`.
- **Prompts are the question only.** They never mention Haya and never contain `ANSWER:` or a file path.

### Adding a task

1. Pick the tier and file by the table above and a free id (`M`/`H` for architecture, `MC`/`HC` for code).
2. For an architecture task, add a solver to `arch-check.ts` that computes the answer from the describe files, then write the `expect`.
   For a code task, plant the fact (and its decoys) in `sample-data`, add a row to the system's `FACTS.md`, and add a check to `code-check.ts`.
3. Run `bun evals/run.ts --selftest` and `bun evals/run.ts --validate`; then run the task in all three arms on Haiku and look at the
   raw transcripts of any failure to confirm the miss is difficulty, not an ambiguous question.

## Result rows

Each line of `results.jsonl` is one run. The scoring fields:

- `correct`: the strict verdict, false when the run errored or the answer has no valid line. On legacy rows it is the old
  containment verdict (see `scoring`).
- `partial`: the graded credit, 0 to 1. Rows from before it have `jaccard` instead; `--rescore` renames it to `partial`.
- `format_ok`: whether a valid `ANSWER:` line was found (absent on legacy rows).
- `correct_containment`: the old substring verdict (every term from `expect` appears in the whole answer, case-insensitive),
  recomputed from `expect`. It reproduces the old verdict and is null for blast.
- `scoring`: `strict` (the answer has an `ANSWER:` line), `heuristic` (blast with no line; `--rescore` only) or `legacy` (another
  format with no line; `--rescore` only). Rows from before this field that have no `partial` are treated as legacy.
- `preview_correct`, `preview_partial` (legacy and heuristic rows) and `preview_line` (legacy rows): a rough strict reading of the
  old prose answer. See "Rescoring old runs".

The other fields are the cost, turns, duration, token counts, tool and Haya/codegraph call counts, `mcp_calls` (`mcp__haya__*` calls, mcp arm only), `tools` (calls by tool name)
and `error`. Older rows may carry `rescored_heuristic: true`; `--rescore` drops it and sets `scoring` instead.

## Rescoring old runs

```bash
bun evals/run.ts --rescore evals/results/<timestamp> --out evals/results/<timestamp>-rescored
```

Pass `--out` (recommended). Without it the results in the given folder are overwritten in place. Each row is rescored as follows:

- An answer with an `ANSWER:` line is scored strictly (`scoring: "strict"`, `format_ok: true`).
- A strict row with no valid line is a format failure: `correct: false`, `partial: 0`.
- A blast answer with no line is scored by a heuristic: the items under the first "affected" heading, before any "teams" heading;
  the root is ignored; the counts are read from the prose. It is kept in the blast numbers, flagged `scoring: "heuristic"`, and
  counted as a format failure (`format_ok: false`). Treat these numbers as approximate.
- Any other answer with no line is `scoring: "legacy"`. `correct` keeps the old containment verdict, and the row is excluded from
  strict accuracy. A preview is added: `preview_correct`, `preview_partial` and `preview_line`, from a rough reading of the prose
  (the first path and class in the first paragraph, the first app, the first list of apps, the first chain). Rows whose preview
  differs from the old verdict are listed in `flips.tsv`.

The previews are only for finding flips to hand-check (open each flip's `answer_tail` in `flips.tsv`). They are not for headline
numbers.

The command also prints the blast exact rate per arm before and after, the legacy containment and preview accuracy per arm
(with pass-to-fail and fail-to-pass flips), and the number of containment recompute mismatches.

## Summary

`summary.md` (written by a run and by `--rescore`):

- Notes at the top: how many rows are legacy (and excluded from the strict figures), and how many blast rows are heuristic.
- "Per arm and task kind": accuracy (strict), containment (secondary: the old substring check, not for blast), format failures,
  cost, tokens, output tokens, turns, tool calls and errors, Haya and codegraph calls, seconds.
- "Accuracy per system-task subtype": ownership, impact, routing, via, blast and blast-events.
- "Per task": correct runs out of runs, per arm.
- "Partial credit": mean partial per arm, and the blast exact rate.
- "Go / no-go": the indicative verdict, from strict accuracy.
- "Legacy rows (containment vs preview strict)": only when there are legacy rows.

## Arms

| arm | work dir | tools | isolates |
| --- | --- | --- | --- |
| `bare` | sample data with every Haya annotation removed (`[App]`, `[Responsibility]`, `[Collaborator]`, `using Haya;`) by `strip-haya.ts`; baseline `CLAUDE.md` | Read, Grep, Glob | what an agent can find in the code with no Haya at all |
| `baseline` | annotated sample data; one-line `CLAUDE.md` | Read, Grep, Glob | what an agent finds when the annotations are in the code but it has no Haya tooling |
| `cli` | baseline plus a `haya` wrapper on PATH that reads a cache built once by `haya cache build` (kept outside the work dir, via `HAYA_CACHE__PATH`); `CLAUDE.md` describes `haya find`, `haya app|system|owner|type show|uses|used-by|impact|ls` and says names are accepted | baseline tools plus `Bash(haya *)` (any other Bash is denied and counted as a tool error) | the effect of the explore CLI |
| `mcp` | baseline plus the same out-of-work-dir cache as `cli`, and the `haya mcp` server registered through `--mcp-config` (`<out>/_cache/mcp-haya.json`, command = the same wrapper as `cli`, args `mcp`, cwd = the work dir); `CLAUDE.md` describes the four tools `find`, `show`, `relations`, `impact` by intent, not syntax | Read, Grep, Glob plus `mcp__haya__find`, `mcp__haya__show`, `mcp__haya__relations`, `mcp__haya__impact`; **no Bash tool at all** | the same facts and data as `cli`, delivered as MCP tools instead of a CLI |
| `codegraph` | baseline plus a prebuilt `.codegraph/` index and a `codegraph` wrapper on PATH; `CLAUDE.md` describes `codegraph explore\|query\|callers\|callees\|impact\|node` | baseline tools plus `Bash(codegraph *)` (other Bash is denied) | a general tree-sitter code graph (https://github.com/colbymchenry/codegraph) as the alternative to Haya's architecture index; it sees code only, not the annotations' meaning |
| `static` | baseline plus `architecture/<system>.yaml` from `haya describe -d members -f yaml`; `CLAUDE.md` points at the folder | Read, Grep, Glob | the same facts as `cli`, delivered as files instead of a CLI |

`bare`, `mcp` and `codegraph` are not in the default `--arms`; ask for them with `--arms bare,baseline,cli,mcp,static,codegraph`.

**Bash confound (`cli` vs `mcp`).** `mcp` has no Bash tool and `cli` carries it (about 1.5K extra input tokens per turn for the tool
definition), and the mcp tool schemas add their own overhead (target under about 1.2K tokens). Both are part of what is compared, but
report cost with and without the difference: read the tool lists in the `init` message of a `raw/*.jsonl` transcript of each arm and
subtract. Also check the first turn of an `mcp` raw transcript: if Claude Code defers the MCP tools behind a tool search, that adds a
turn to every `mcp` run. `haya_calls` counts both Bash `haya ...` commands and `mcp__haya__*` tool calls; `mcp_calls` counts only the
latter (absent on rows of other arms). The `bare` arm's `CLAUDE.md` is identical to
baseline's. The old `cli-hybrid`, `cli-routed` and `cli-routed-sem` arms were removed with the `haya query` command and the Ferret search they depended on (their results stay under `results/` for reference only). `strip-haya.ts` also runs standalone on a directory, in place: `bun evals/strip-haya.ts <dir>`. It scans C#
(balanced brackets, strings, comments) and removes only Haya attribute sections, keeping other attributes such as
`[Obsolete]`, and tidies the blank lines so the code reads naturally.

The `bare` arm cannot answer ownership, tier or lifecycle questions unless the docs or code happen to mention them,
because those facts exist only in the annotations. Read accuracy per subtype (the "Accuracy per system-task subtype"
table in `summary.md`: ownership, impact, routing, via, blast) rather than the overall figure.

Each run gets a fresh temp copy of `sample-data` without `bin`, `obj`, `FACTS.md`, `CONVENTIONS.md`, `README.md`,
`check.ts` and `Directory.Build.props`, so the agent cannot read the answers or find the repo path (absolute paths are also
stripped from the cache). The copy is deleted after the run unless `--keep`.

## Run

Prerequisites: `claude` on PATH and logged in, Bun, the .NET SDK, then

```bash
dotnet build src/Haya.Tool                         # produces src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll
dotnet build evals/sample-data/<each system>/<System>.sln   # the cache build needs obj/ for every app (or build each system)
bun evals/run.ts --dry-run --tasks all --arms baseline,cli,static --repeats 1   # prints every command
bun evals/run.ts --tasks all --arms baseline,cli,static --repeats 3             # the full run
bun evals/run.ts --tasks L01,S13 --arms baseline,cli --repeats 1 --model claude-haiku-5-5   # a cheap smoke test
```

Flags (as in `bun evals/run.ts --help`):

- `--tasks <ids|all>`: comma separated task ids (default all).
- `--tiers <list>`: `easy,medium,hard` (default all), applied on top of `--tasks`.
- `--arms <list>`: `bare,baseline,cli,mcp,static,codegraph` (default `baseline,cli,static`). `mcp` needs the same cache and wrapper as `cli`.
- `--repeats <n>`: runs per task and arm (default 3).
- `--model <id>`: default `claude-sonnet-5-5`.
- `--out <dir>`: default `evals/results/<timestamp>/`.
- `--max-budget <usd>`: passed to `claude --max-budget-usd`, per run (default 1).
- `--timeout <seconds>`: per run (default 600).
- `--tool <path>`: `Haya.Tool.dll` (default `src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll`).
- `--keep`: keep the temp work dirs.
- `--dry-run`: print the commands, run nothing.
- `--validate`: check every task's expect against FACTS.md, the sample code and the describe files, then exit.
- `--selftest`: unit-check the ANSWER-line scorer of every format on hand-written answers, then exit.
- `--rescore <results dir>`: rescore `<dir>/results.jsonl` with the current scorer and rewrite `summary.md`, `results.jsonl` and
  `flips.tsv` (in place, or into `--out`; always pass `--out` for sets under `evals/results`). See "Rescoring old runs".

The `codegraph` arm needs codegraph v1.6.2 installed with mise (`mise use -g github:colbymchenry/codegraph@1.6.2`); the binary is
not on PATH, the harness uses `~/.local/share/mise/installs/github-colbymchenry-codegraph/1.6.2/bin/codegraph` unless
`--codegraph-bin`/`CODEGRAPH_BIN` says otherwise. It is indexed once (about 2 s, 660 files, 8.3K symbols) from a filtered copy
of `sample-data` (same exclusions as the work dirs, so FACTS.md cannot leak) into `_cache/codegraph-index`; the `.codegraph/`
folder holds only relative paths and is copied into each work dir. The wrapper sets `CODEGRAPH_TELEMETRY=0` and
`DO_NOT_TRACK=1`. `codegraph_calls` is counted like `haya_calls`.

### Offline retrieval check

`bun evals/retrieval.ts [--out <dir>] [--rebuild] [--verbose]` needs no agent and costs nothing (about 2.5 minutes, mostly the
two cache builds). It builds a lexical and a hybrid cache (`haya cache build --search lexical|hybrid`, sequentially) from
`sample-data` into `<out>` (default `results/retrieval`; use a fresh `--out` after a tool change, since a stale cache is
reused), then runs `haya find --json` with each localization task prompt (target: the class), each code-tier `location` task,
each routing, ownership and impact prompt (target: the expected app(s)), and 16 hand-written paraphrases that share no
identifier or responsibility word with their target. The same queries go to `ferret --lex|--sem|--hybrid` over a filtered copy of
`sample-data`. It prints recall@1/3/5 per group and mode at entity level (haya only) and at file level (all five modes), the
ranks that differ, five decoy cases (a known wrong file that should rank below the target) and the build times and sizes.

`haya find` returns results grouped by kind and caps types at 5, so a target counts at its rank inside its own group (the
better of `types` and `apps` where both apply). The hybrid cache needs the Ferret model; set `FERRET_MODEL_DIR` if it is not at
`~/.cache/ferret/models/bge-small-en-v1.5-int8`, and runs are offline (`FERRET_OFFLINE=1`).

The cache (`haya cache build`, about 40 s) and the `architecture/` files are built once per session, into `_cache/`, outside any timed run, and copied into each work dir. One shared build also avoids the Roslyn race that parallel builds had.

### The exact claude command

Run with the work dir as cwd, `CLAUDE_CODE_DISABLE_AUTO_MEMORY=1`, and for `cli` and `codegraph` `PATH=<out>/_cache/bin:$PATH`. The `mcp` arm
uses `--tools Read,Grep,Glob` (no Bash), the four `mcp__haya__*` names added to `--allowedTools`, and `--mcp-config <out>/_cache/mcp-haya.json`
before `--strict-mcp-config`:

```bash
claude -p "<prompt>" --output-format stream-json --verbose --model claude-sonnet-5-5 \
  --tools Read,Grep,Glob[,Bash] --allowedTools 'Read,Grep,Glob[,Bash(haya *)|Bash(codegraph *)]' \
  --disallowedTools 'Bash(cat),Bash(cat *),Bash(sed),Bash(sed *),...' --permission-mode dontAsk \
  --setting-sources project --strict-mcp-config --disable-slash-commands --no-session-persistence \
  --max-budget-usd 1
```

- `--tools` limits the tool set (and its token overhead); `--allowedTools` plus `dontAsk` means nothing prompts and
  anything not allowed is denied.
- `dontAsk` still auto-approves read-only shell commands (`cat`, `sed`, `ls`, `find`, `head`, ...), which gave the Bash arms
  extra file access. `--disallowedTools` denies them (`READ_ONLY_SHELL` in `run.ts`) in every arm, so file access is only
  Read/Grep/Glob plus the arm's own CLI. A side effect: piping CLI output (`haya ... | head`) or chaining another command is
  denied and counts as a tool error. Runs before this change (all of them up to `arch-opus`) did not have the deny list.
- `--setting-sources project` skips user and local settings (hooks, plugins, permissions); `--strict-mcp-config` with no
  `--mcp-config` means no MCP servers; there are no skills or slash commands. The work dir is outside any repo, so only
  its own `CLAUDE.md` is read.
- `stream-json --verbose` is used instead of `json` so tool calls and tool errors can be counted. The final `result`
  message carries `result`, `total_cost_usd`, `num_turns`, `duration_ms` and `usage`.
- `--bare` was not used: it only authenticates with `ANTHROPIC_API_KEY` and skips CLAUDE.md discovery, which the arms need.

## Cost warning

The full task set is 111 tasks (41 easy, 16 medium, 54 hard). One pass of 3 repeats over 3 arms is 999 agent sessions. Measured
means from earlier runs: Haiku about $0.003 per session, Sonnet about $0.03 (a session reads 25-70k tokens, mostly cached), so
roughly $1 for Haiku and $10 to $15 for Sonnet over the old easy set; the harder tiers cost more per session. `--max-budget` caps
each session, not the whole run. Start with a smoke test (`--tasks S01,S04,S23,L02 --arms bare,baseline,cli --repeats 1
--model claude-haiku-5-5` is about $0.10), then a Haiku pilot, before any Sonnet matrix.

## Go / no-go

From the research doc: continue if the Haya arm (here `cli`) matches baseline correctness with clearly fewer tokens or
turns, or answers system questions the baseline gets wrong. `summary.md` computes this as: cli strict accuracy >= baseline, and
mean tokens or mean turns at least 20% lower, or higher strict accuracy on system tasks. Treat it as indicative: with a few
repeats the difference between arms is mostly noise.

For `mcp` against `cli`, `compare.ts` applies the bar from the MCP plan: accuracy non-inferior (`mcp` right on at least `cli` minus one
task, in every tier) and mean cost or mean turns at least 20% lower. It is paired per task, so run both arms on the same tasks, model and
day.

## Known limitations

- The `static` and `cli` arms share the same facts (both come from the same describe at `members` plus, for cli, the type
  graph). Static beating or matching cli says the content helps, not that the CLI does; static is only a fair contrast for
  the architecture layer (system tasks).
- The sample data is small (50 apps), so grep is strong on localization; the headroom is mainly in system questions and in the medium and hard tiers.
- `retrieval.ts` can only measure recall to k = 5: `haya find` caps types at 5 per query and has no `--limit`. It also cannot compare to the old numbers (a different command and result shape), so treat its table as a new baseline.
- Technology differs between the sample code (`.NET 10`) and the describe files for 16 apps, on purpose. The code is the source of truth for technology, so tasks do not use `tech` (see the tiers section).
- The `ANSWER:` line alone decides `correct`. Containment is only a secondary column (`correct_containment`, kept for comparison
  with older runs), and the two can disagree in either direction. Runs from before the `ANSWER:` line are legacy: their old
  verdict is kept for reference and they are left out of strict accuracy. Blast prompts have not changed, so blast rows from
  older runs can be rescored with `--rescore` (heuristic where there is no line).
- Cached tokens dominate; compare `total_tokens` and `cost_usd` together.
- `evals/sample-data` line numbers in `FACTS.md` are not used by the checks.
