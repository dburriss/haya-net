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

Task schema: `id`, `kind`, `target`, `prompt`, `expected` (strings), `check` (`all`|`any`). Case and path separators are
normalised before matching. Localization tasks expect the file path (relative to the system folder) and the class;
system tasks expect app, team or class names. Prompts never mention Haya. `bun evals/run.ts --validate` checks that
every expected string exists in the sample data or describe files, and recomputes each `blast` answer from the describe files.
`bun evals/run.ts --selftest` unit-checks the `exact` scorer.

`system` tasks with `subtype: blast` or `blast-events` ask "if <App> goes down, how many apps and teams are affected?" and use
`check: exact`, with `root`, `expected_set` (app names), `expected_teams` and `expected_counts: { apps, teams }`. Two readings:

- `blast` (S17-S22), the dependency reading: an app is affected if it depends on the root directly or through other apps (calls
  it, publishes to it or reads from it). An app that only consumes events the root publishes does not count.
- `blast-events` (S23-S26), the event-chain reading: also count the apps that consume events or messages the root (or any
  affected app) publishes, and what depends on them. Only roots whose answer differs from the dependency reading are here
  (OrderService, and the apps that depend on it: OrdersDb, StockDb, StockReservation). The expected sets come from
  `haya query impact --through-events` and are cross-checked by `blast-check.ts` (publish or consume is a text heuristic on the
  collaborator's data description, see ADR021).

Every blast prompt tells the agent not to list the root and to finish with exactly one line:
`ANSWER: apps=<comma-separated app names> | teams=<comma-separated team names> | counts=<apps>,<teams>`. Only that line (the last
one starting with `ANSWER:`) is scored; the prose is ignored. Correct means the apps equal the expected set and the teams equal the
expected teams (case-insensitive, trimmed), and both counts equal the expected counts and the sizes of the listed sets. The root in
the list is an extra, so it fails. A missing or malformed line is incorrect with Jaccard 0. The Jaccard over apps goes to
`results.jsonl` as `jaccard` (averaged per arm in `summary.md`).

`bun evals/run.ts --rescore <results dir> [--out <dir>]` recomputes `correct` and `jaccard` of the blast rows of an existing run with
the current scorer and rewrites `results.jsonl` and `summary.md` (in place, or into `--out`; copy a run first if you want to keep
the original). It prints the blast exact rate per arm before and after. Answers from before the `ANSWER:` line existed are
scored by a heuristic (app names from the bullet or numbered items under the first "affected" heading, before any "teams" heading;
the root is ignored; counts are looked for in the prose) and get `rescored_heuristic: true`; treat those numbers as approximate.

## Arms

| arm | work dir | tools | isolates |
| --- | --- | --- | --- |
| `bare` | sample data with every Haya annotation removed (`[Meta]`, `[Responsibility]`, `[Collaborator]`, `using Haya;`) by `strip-haya.ts`; baseline `CLAUDE.md` | Read, Grep, Glob | what an agent can find in the code with no Haya at all |
| `baseline` | annotated sample data; one-line `CLAUDE.md` | Read, Grep, Glob | what an agent finds when the annotations are in the code but it has no Haya tooling |
| `cli` | baseline plus `.haya/index` and a `haya` wrapper on PATH; `CLAUDE.md` adds a note on `haya query find\|neighbours\|get\|impact` and the id style | baseline tools plus `Bash(haya *)` (any other Bash is denied and counted as a tool error) | the effect of the query CLI |
| `cli-hybrid` | exactly `cli` (same `CLAUDE.md`, tools and deny list) but the index was built with `haya index --search hybrid`, so `find` fuses BM25 and semantic (bge-small, int8) rankings with RRF; the `haya` wrapper (`_cache/bin-hybrid`) sets `FERRET_OFFLINE=1` | as `cli` | whether semantic search helps vocabulary-mismatch questions (experimental, see ADR021) |
| `codegraph` | baseline plus a prebuilt `.codegraph/` index and a `codegraph` wrapper on PATH; `CLAUDE.md` describes `codegraph explore\|query\|callers\|callees\|impact\|node` | baseline tools plus `Bash(codegraph *)` (other Bash is denied) | a general tree-sitter code graph (https://github.com/colbymchenry/codegraph) as the alternative to Haya's architecture index; it sees code only, not the annotations' meaning |
| `static` | baseline plus `architecture/<system>.yaml` from `haya describe -d members -f yaml`; `CLAUDE.md` points at the folder | Read, Grep, Glob | the same facts as `cli`, delivered as files instead of a CLI |

`bare`, `cli-hybrid` and `codegraph` are not in the default `--arms`; ask for them with `--arms bare,baseline,cli,cli-hybrid,static,codegraph`. Its `CLAUDE.md` is identical to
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

Flags: `--tasks <ids|all>`, `--arms`, `--repeats` (3), `--model` (`claude-sonnet-5-5`), `--out`, `--max-budget <usd>` (per run,
default 1, `0` for none), `--timeout <s>` (600), `--tool <Haya.Tool.dll>`, `--codegraph-bin <path>` (or `CODEGRAPH_BIN`), `--keep`, `--dry-run`, `--validate`, `--selftest`, `--rescore <dir>`.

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

Each `results.jsonl` row: task, kind, arm, repeat, model, correct, answer, cost_usd, turns, duration_ms, the four token
counts and `total_tokens`, `tool_calls`, `tool_errors`, `haya_calls`, `codegraph_calls`, `tools` (calls by tool name), error.

## Cost warning

A full run is 41 tasks x 3 arms x 3 repeats = 369 agent sessions. At Sonnet prices expect on the order of tens of USD
(a session reads 25-70k tokens, mostly cached); `--max-budget` caps each session, not the whole run. Start with the
smoke test above, then one arm and one repeat, before the full matrix.

## Go / no-go

From the research doc: continue if the Haya arm (here `cli`) matches baseline correctness with clearly fewer tokens or
turns, or answers system questions the baseline gets wrong. `summary.md` computes this as: cli accuracy >= baseline, and
mean tokens or mean turns at least 20% lower, or higher accuracy on system tasks. Treat it as indicative: with a few
repeats the difference between arms is mostly noise.

## Known limitations

- The `static` and `cli` arms share the same facts (both come from the same describe at `members` plus, for cli, the type
  graph). Static beating or matching cli says the content helps, not that the CLI does; static is only a fair contrast for
  the architecture layer (system tasks).
- The sample data is small (50 apps), so grep is strong on localization; the headroom is mainly in system questions.
- `check: all|any` is string containment: it can pass an answer that lists extra apps, and fail a correct answer that uses other
  names. Read the `answer` field of failures before trusting a number. `check: exact` scores only the `ANSWER:` line.
- Cached tokens dominate; compare `total_tokens` and `cost_usd` together.
- `evals/sample-data` line numbers in `FACTS.md` are not used by the checks.
