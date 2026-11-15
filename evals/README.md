# Agent code-context evals

Does a coding agent answer code and architecture questions better, or cheaper, when it can use `haya query`? This
harness runs headless Claude Code over a fixed task set in four arms (plus optional `codegraph` and `cli-hybrid` comparison arms) and compares accuracy, cost, tokens, turns and
tool calls. Background: `research/agent-code-context.md` (Evaluation) and `docs/adr/ADR021-agent-query-index.md`.

## Layout

| Path | What |
| --- | --- |
| `sample-data/` | The C# organisation the agent works on (50 apps, 9 systems) and its 114 planted facts. Not edited by the harness. |
| `tasks.yaml` | 41 tasks: 15 `localization` (from `FACTS.md`, 11 with vocabulary mismatch) and 26 `system` (ownership, impact, routing, `via` chains, 6 `blast` and 4 `blast-events` tasks, derived from `examples/org-explorer/describe/*`). |
| `blast-check.ts` | Independent computation of the blast radius from the describe files (no Haya code); `--validate` cross-checks every blast task with it. Run it directly to print both readings for every app. |
| `arms/<arm>/CLAUDE.md` | The memory file each arm gets. |
| `run.ts` | The runner (Bun, no dependencies). |
| `results/<timestamp>/` | `results.jsonl`, `summary.md`, `raw/*.jsonl` (full stream per run), `_cache/`. Git-ignored. |

## Tasks and scoring

A task has `id`, `kind` (`localization` or `system`), `target`, `prompt` (the question only), `format` and `expect`. Optional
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
  `haya query impact --through-events` and are cross-checked by `blast-check.ts` (publish or consume is a text heuristic on the
  collaborator's data description, see ADR021).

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

The other fields are the cost, turns, duration, token counts, tool and Haya/codegraph call counts, `tools` (calls by tool name)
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
| `bare` | sample data with every Haya annotation removed (`[Meta]`, `[Responsibility]`, `[Collaborator]`, `using Haya;`) by `strip-haya.ts`; baseline `CLAUDE.md` | Read, Grep, Glob | what an agent can find in the code with no Haya at all |
| `baseline` | annotated sample data; one-line `CLAUDE.md` | Read, Grep, Glob | what an agent finds when the annotations are in the code but it has no Haya tooling |
| `cli` | baseline plus `.haya/index` and a `haya` wrapper on PATH; `CLAUDE.md` adds a note on `haya query find\|neighbours\|get\|impact` and the id style | baseline tools plus `Bash(haya *)` (any other Bash is denied and counted as a tool error) | the effect of the query CLI |
| `cli-hybrid` | exactly `cli` (same `CLAUDE.md`, tools and deny list) but the index was built with `haya index --search hybrid`, so `find` fuses BM25 and semantic (bge-small, int8) rankings with RRF; the `haya` wrapper (`_cache/bin-hybrid`) sets `FERRET_OFFLINE=1` | as `cli` | whether semantic search helps vocabulary-mismatch questions (experimental, see ADR021) |
| `cli-routed` | exactly `cli` (same tools, wrapper, PATH and index) but its `CLAUDE.md` adds a routing rule: architecture questions go to `haya query`, code questions to Grep/Glob/Read | as `cli` | whether telling the agent which tool to use for which kind of question beats leaving the choice open |
| `cli-routed-sem` | `cli-routed` plus `ferret` (global dotnet tool, v0.2.0): each run gets its own `FERRET_CACHE_DIR` (outside the work dir) with a prebuilt `ferret --index --sem .`, offline (`FERRET_OFFLINE=1`, model from `--ferret-model-dir`/`FERRET_MODEL_DIR`, default `~/.cache/ferret/models/bge-small-en-v1.5-int8`); `CLAUDE.md` routes code questions to `ferret --sem`/`ferret -n` | Read, Grep, Glob plus `Bash(haya *)` and `Bash(ferret *)` | whether semantic code search improves the code (localization) questions; `ferret_calls` is counted like `haya_calls` |
| `codegraph` | baseline plus a prebuilt `.codegraph/` index and a `codegraph` wrapper on PATH; `CLAUDE.md` describes `codegraph explore\|query\|callers\|callees\|impact\|node` | baseline tools plus `Bash(codegraph *)` (other Bash is denied) | a general tree-sitter code graph (https://github.com/colbymchenry/codegraph) as the alternative to Haya's architecture index; it sees code only, not the annotations' meaning |
| `static` | baseline plus `architecture/<system>.yaml` from `haya describe -d members -f yaml`; `CLAUDE.md` points at the folder | Read, Grep, Glob | the same facts as `cli`, delivered as files instead of a CLI |

`bare`, `cli-hybrid`, `cli-routed`, `cli-routed-sem` and `codegraph` are not in the default `--arms`; ask for them with `--arms bare,baseline,cli,cli-hybrid,cli-routed,cli-routed-sem,static,codegraph`. Its `CLAUDE.md` is identical to
baseline's. `strip-haya.ts` also runs standalone on a directory, in place: `bun evals/strip-haya.ts <dir>`. It scans C#
(balanced brackets, strings, comments) and removes only Haya attribute sections, keeping other attributes such as
`[Obsolete]`, and tidies the blank lines so the code reads naturally.

The `bare` arm cannot answer ownership, tier or lifecycle questions unless the docs or code happen to mention them,
because those facts exist only in the annotations. Read accuracy per subtype (the "Accuracy per system-task subtype"
table in `summary.md`: ownership, impact, routing, via, blast) rather than the overall figure.

Each run gets a fresh temp copy of `sample-data` without `bin`, `obj`, `FACTS.md`, `CONVENTIONS.md`, `README.md`,
`check.ts` and `Directory.Build.props`, so the agent cannot read the answers or find the repo path (absolute paths are also
stripped from the index). The copy is deleted after the run unless `--keep`.

## Run

Prerequisites: `claude` on PATH and logged in, Bun, the .NET SDK, then

```bash
dotnet build src/Haya.Tool                         # produces src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll
dotnet build evals/sample-data/<each system>/<System>.sln   # the index needs obj/ for every app (or build each system)
bun evals/run.ts --dry-run --tasks all --arms baseline,cli,static --repeats 1   # prints every command
bun evals/run.ts --tasks all --arms baseline,cli,static --repeats 3             # the full run
bun evals/run.ts --tasks L01,S13 --arms baseline,cli --repeats 1 --model claude-haiku-5-5   # a cheap smoke test
```

Flags (as in `bun evals/run.ts --help`):

- `--tasks <ids|all>`: comma separated task ids (default all).
- `--ferret-model-dir <dir>`: semantic model for `cli-routed-sem` (default `~/.cache/ferret/models/bge-small-en-v1.5-int8`, or env `FERRET_MODEL_DIR`).
- `--arms <list>`: `bare,baseline,cli,cli-hybrid,cli-routed,cli-routed-sem,static,codegraph` (default `baseline,cli,static`).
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

The `cli-hybrid` index is built into `_cache/index-hybrid` with `haya index --search hybrid` (about 35 s once the model is
present). The first build downloads the bge-small-en-v1.5 int8 model (~32 MB) once into the per-user cache
(`<local app data>/haya/ferret`, or `FERRET_MODEL_DIR` when set); it is not copied into the index or the work dirs, and runs
never touch the network (`FERRET_OFFLINE=1` in the wrapper). The Ferret index files key on the work dir path, so the first
`haya` call in each `cli-hybrid` run re-embeds the 2.2K documents (about 3 s of wall time, counted in that run's duration).
Index files hold no absolute repo path (`index.json` has the prefix stripped, as for `cli`).

`haya index --search lexical|hybrid` (default lexical) records the mode in `index.json`; `haya query find` uses it unless
`--mode lexical|hybrid` overrides.

### Offline retrieval check

`bun evals/retrieval.ts [--out <dir>] [--rebuild] [--verbose]` needs no agent and costs nothing: it builds a lexical and a hybrid
index (sequentially) from `sample-data` into `<out>` (default `results/retrieval`), runs `haya query find --json` with each
localization task prompt (target: the class) and each routing, ownership and impact prompt (target: the expected app(s), a hit is
the app or anything inside it), and with 16 hand-written paraphrases that share no identifier or responsibility word with their
target. It prints recall@1/5/10 per group and mode, the ranks that differ, and the index build time and size.

The index (about 30 s) and the `architecture/` files are built once per session, outside any timed run.

### The exact claude command

Run with the work dir as cwd, `CLAUDE_CODE_DISABLE_AUTO_MEMORY=1`, and for `cli` and `codegraph` `PATH=<out>/_cache/bin:$PATH`:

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

A full run is 41 tasks x 3 arms x 3 repeats = 369 agent sessions. At Sonnet prices expect on the order of tens of USD
(a session reads 25-70k tokens, mostly cached); `--max-budget` caps each session, not the whole run. Start with the
smoke test above, then one arm and one repeat, before the full matrix.

## Go / no-go

From the research doc: continue if the Haya arm (here `cli`) matches baseline correctness with clearly fewer tokens or
turns, or answers system questions the baseline gets wrong. `summary.md` computes this as: cli strict accuracy >= baseline, and
mean tokens or mean turns at least 20% lower, or higher strict accuracy on system tasks. Treat it as indicative: with a few
repeats the difference between arms is mostly noise.

## Known limitations

- The `static` and `cli` arms share the same facts (both come from the same describe at `members` plus, for cli, the type
  graph). Static beating or matching cli says the content helps, not that the CLI does; static is only a fair contrast for
  the architecture layer (system tasks).
- The sample data is small (50 apps), so grep is strong on localization; the headroom is mainly in system questions.
- The `ANSWER:` line alone decides `correct`. Containment is only a secondary column (`correct_containment`, kept for comparison
  with older runs), and the two can disagree in either direction. Runs from before the `ANSWER:` line are legacy: their old
  verdict is kept for reference and they are left out of strict accuracy. Blast prompts have not changed, so blast rows from
  older runs can be rescored with `--rescore` (heuristic where there is no line).
- Cached tokens dominate; compare `total_tokens` and `cost_usd` together.
- `evals/sample-data` line numbers in `FACTS.md` are not used by the checks.
