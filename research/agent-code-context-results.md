# Haya as code context for coding agents: eval results

Status: PoC evaluated on branch `poc/agent-code-context` (2026-11-12). This doc reports the results of the PoC proposed in
`research/agent-code-context.md`. The query index is described in `docs/adr/ADR021-agent-query-index.md`, and the harness
in `evals/README.md`.

**Verdict:**
- **GO for architecture and cross-repo questions.**
  - On ownership, impact, routing and blast-radius questions, the `haya query` arm ("haya cli") is as accurate as, or
    more accurate than, the grep baseline on all three models.
  - It is about 3.4× cheaper on all three: Haiku, Sonnet and Opus.
  - On blast radius it is 4.5–8× cheaper, and it uses about 30–60K tokens whatever the question.
- **No gain for code-location questions.**
  - Finding a file or class is no more accurate with the index.
  - It costs about the same as grep on Sonnet and 17% more on Haiku (containment-scored runs; the strict rerun, below,
    gives -1% on Sonnet and +8% on Haiku).
- **The accuracy gain comes mostly from the annotations; the cost saving comes from the index.**
- **Comparison with [codegraph](https://github.com/colbymchenry/codegraph):** a code-level tree-sitter graph tool, tested
  as a fourth arm. It was not cheaper than grep on our code questions, and it behaves like the baseline on architecture
  questions. The two tools cover different layers.
- **Hybrid search (BM25 plus embeddings) in `find` is roughly neutral on this sample.**
  - It ranks much better offline: the target is in the top 5 for 45% of vocabulary-mismatch questions, against 18% with
    lexical search.
  - That barely moves agent accuracy: Sonnet code questions go from 93% to 98%, and Haiku loses one lookup task
    (containment-scored; under strict scoring hybrid is 96% on Sonnet code questions and 96% on Haiku, see H7).
  - Cost stays within ±15%.
  - The bigger lever is what the indexed documents contain: lifecycle, tier and kind are missing today.
- **Strict scoring (H7) confirms the picture on the 31 lookup and code tasks, for Haiku and Sonnet.**
  - Every answer now ends in a machine-parsed `ANSWER:` line, scored per format, not by substring containment.
  - haya cli is the only arm at 100% strict accuracy on both models (93/93 runs each). Baseline is 100% on Haiku and
    99% on Sonnet (92/93).
  - `bare` drops from 97% to 86% (Haiku) and 92% (Sonnet), because containment passed wrong ownership answers.
  - The differences between the four annotated arms are 0–4 runs out of 93. Read them as "no arm is clearly worse",
    not as a ranking.

- **Three `haya query` fixes cut architecture cost again on every model; routing by question type does not help.**
  - The extra haya calls came from three gaps in `haya query`, not from verbose output: `find` hid apps behind their
    own types, there was no lifecycle search, and `impact` did not say why an app is affected. All three are fixed.
  - With the fixes and the original `cli` wording plus the new options ("cli v3"), every architecture answer is
    right on all three models. Sonnet lookups cost $0.0170 per run (baseline $0.0322) and blast $0.0209 (baseline
    $0.125). Opus lookups are 28% cheaper than baseline and blast 5.7×; Haiku blast 7×.
  - Code questions on Sonnet cost $0.0308 per run, 7% under a same-day baseline ($0.0330), at 43/45 against 45/45:
    the two misses are decoy tasks that every setup misses now and then.
  - Telling the agent "haya for architecture, grep for code" made Sonnet stop using `find` on code and cost 12% more
    there, with or without an explicit ban. It only helped Haiku's blast questions ($0.0020 against $0.0026).
  - Semantic code search (ferret `--sem`) in a routed arm cost the same and lost 4 code answers to decoy files.

## Contents

1. [What was built](#what-was-built)
2. [Eval approach](#eval-approach)
3. [Results](#results)
4. [Findings](#findings)
5. [Related work: codegraph](#related-work-codegraph)
6. [Threats to validity](#threats-to-validity)
7. [Next steps](#next-steps)
8. [Reproducing](#reproducing)
9. [Notes: improvement points from the PoC](#notes-improvement-points-from-the-poc)

## What was built

**`haya index` and `haya query`.** The commands are .NET only; Bun support is a tracked gap.

`haya index <sln…>` analyses the solutions once and writes `.haya/index/`. That holds `index.json`, which is the
describe document at `members` detail plus the full type graph per app, and one text document per entity, ranked with
Ferret (lexical BM25).

`haya query` reads that index:

| Subcommand | What it answers |
| --- | --- |
| `find <terms>` | ranked entity search. Filters: `--kind`, `--system`, `--owner`. Lexical by default; an index built with `haya index --search hybrid` also ranks by embeddings, and `--mode` overrides the mode per query. |
| `neighbours <id>` | what an entity contains, references, inherits, depends on and collaborates with. Options: `--direction`, `--edges`, `--depth ≤ 2`. |
| `get <id> [--full]` | one entity's details. |
| `impact <id> [--through-events]` | the apps and teams affected if an app goes down. It walks inbound app-level dependencies, transitively. |

- Entities are systems, apps, people and every source type.
- Ids are stable, for example `sys:ordering`, `app:billing_ledger_service` and
  `t:Shop.Billing.LedgerService.LedgerService`.
- Output is compact text, about 1–2K tokens per call. `--json` is also available.

**Shared building blocks.** No analysis was duplicated. The index reuses these existing pieces, with only small
changes:
- the input loader, moved to `Inputs.fs`;
- `Descriptors.getAnalysisWithOptions`, which now keeps the type graph it already built;
- `TypeNode.Line`;
- `Graph.ofApps`.

The index model and all query logic (`Haya.Core/Index.fs`) are Fable-safe. Only the Ferret search is .NET-specific.

## Eval approach

### Sample data (`evals/sample-data/`)

The sample is a realistic multi-repo C# organisation that mirrors `examples/org-explorer`. Where org-explorer has only
definitions, this sample has real classes.

- **Size:**
  - 9 systems and 50 apps.
  - 660 C# files and 26,101 lines, of which about 20,600 are code.
  - 74 JSON config files and about 50 READMEs.
  - 3.8 MB without build output.
  
  That is about 500 lines per app: the whole "organisation" is the size of one medium service repo. A real estate
  with 50 apps would more likely have 0.5–5 million lines.
- **Repos:** one solution per app, standing in for one repo each. A `<System>.sln` per system exists only for
  building.
- **Language:** every app is C#, including those that are JavaScript in org-explorer.
- **Annotations:** `[Meta]`, `[Responsibility]` and `[Collaborator]` match org-explorer exactly. `check.ts` diffs
  `haya describe` output against org-explorer and passes for all 50 apps.
- **Code:** domain records, DTOs, validators, repositories, options, unannotated services, config files and READMEs.
- **`via` chains:** the documented chains are real code paths. For example, CheckoutApi reaches the PaymentsApi
  client through `CheckoutHandler` and then `IPaymentPort`.
- **Vendor libraries:** small local stubs marked `<auto-generated>`, so they stay out of the type graph.
- **Planted facts:** 251, listed in a per-system `FACTS.md`. Examples are tax rounding in `PricingCalculator`, the
  retry policy in `CarrierGateway` and refund limits in `RefundService`.

### Tasks (`evals/tasks.yaml`, 41 tasks)

| Group | Tasks | What it asks | Scoring (H7, strict `ANSWER:` line) |
| --- | --- | --- | --- |
| Code: localization, literal | 4 (L01–L15 without the tag) | "Where is the code that …", using the code's own words | `location` format: file path and class must match; member optional |
| Code: localization, vocabulary mismatch | 11 (tagged `vocab-mismatch`) | Same, phrased without the identifiers (e.g. "throttle failed logins" → `LoginAttemptTracker`) | `location`, same |
| Code: `via` chains | 3 (S13–S15) | "Through which classes does X reach Y?" | `chain` format: the same sequence, both ends included |
| Architecture: lookup | 13 (S01–S12, S16) | Ownership, lifecycle, impact of a contract change, "which app is responsible for X" | `app-team`, `app-external` (fields equal) or `apps` (same set; `none` is the empty set) |
| Architecture: blast radius, dependency reading | 6 (S17–S22) | "If X goes down, how many unique apps and teams are affected?" (apps that depend on X, transitively) | exact |
| Architecture: blast radius, event-chain reading | 4 (S23–S26) | Same, also counting apps that consume events published by affected apps | exact |

- **Answers have two independent sources:**
  - `haya query impact`;
  - `evals/blast-check.ts`, which computes the answers from the describe files without Haya code.

  `run.ts --validate` checks that the two agree.
- **The two readings are asked separately** because "affected" is ambiguous when an app only consumes events from the
  root. Only roots whose answers differ between the readings appear in `blast-events`.
- **Exact scoring:**
  - The prompt asks for one final line: `ANSWER: apps=… | teams=… | counts=n,m`.
  - Only that line is scored. The app set, the team set and both counts must all match.
  - Team names are normalised, so "Billing" and "Billing team" are equal.
  - A Jaccard score over the apps is also recorded.
- **Strict scoring for the 31 non-blast tasks (H7).**
  - Before H7, `check: all/any` was substring containment on the whole answer. It passed answers with extra items and
    failed answers that used other names.
  - Now the prompt asks for one `ANSWER:` line in the task's format, and only that line is scored. Formats, the
    normalisation rules and the row fields are in [`evals/README.md`](../evals/README.md).
  - **Partial credit** (file, class and member of three; fields right of two; Jaccard of an app set; LCS of a chain) is
    recorded as `partial`. It never decides `correct`.
  - The old containment verdict is still stored per row as `correct_containment`, so the two can be compared on the same
    answer.
  - `run.ts --validate` recomputes every expectation from `FACTS.md` and the describe files, and checks that the blast
    prompts are byte-identical (SHA-256) to before.
- **Prompts never mention Haya or codegraph.**

### Arms

| Arm | Working copy | Tools | Isolates |
| --- | --- | --- | --- |
| `bare` | sample data with every Haya attribute and `using Haya;` stripped (`strip-haya.ts`) | Read, Grep, Glob | an agent with no Haya at all |
| `baseline` | annotated sample data | Read, Grep, Glob | the annotations alone |
| `cli` (haya cli) | baseline plus a prebuilt `.haya/index` and `haya` on PATH | baseline plus `Bash(haya *)` | the Haya query CLI |
| `cli-hybrid` (haya cli hybrid) | as `cli`, but the index is built with `--search hybrid`, so `find` fuses BM25 and embeddings (bge-small-en-v1.5) with RRF. Runs are offline (`FERRET_OFFLINE=1`). | as `cli` | ranking in `find` |
| `codegraph` | baseline plus a prebuilt `.codegraph/` (v1.6.2, telemetry off) and `codegraph` on PATH | baseline plus `Bash(codegraph *)` | a code-level graph tool (see [Related work](#related-work-codegraph)) |
| `static` | baseline plus `architecture/<system>.yaml` from `describe` | Read, Grep, Glob | content vs delivery. Not run in the final matrix; see [Threats](#threats-to-validity). |
| `cli-routed` | as `cli` | as `cli` | routing: `CLAUDE.md` says haya for architecture, Grep/Glob/Read for code, haya then Grep for "code inside a named app" |
| `cli-routed-sem` | as `cli`, plus a prebuilt ferret semantic index of the working copy (built before the agent starts, not timed) | as `cli` plus `Bash(ferret *)` | ferret `--sem` instead of Grep for code questions |

**Each arm gets a minimal `CLAUDE.md`:**
- `bare` and `baseline`: one line, "a multi-repo sample of an online shop, one folder per system".
- `cli` and `cli-hybrid` (162 words, identical until the haya fixes; `cli` now also names `--lifecycle` and the
  impact reasons, see the routing section) and `codegraph` (169 words) add:
  - when to use the tool;
  - its commands;
  - "read the source for the exact code";
  - "run one command per call".

  Each describes its tool's strengths fairly.

**Shell lockdown.** In `dontAsk` mode, Claude Code still auto-approves read-only shell commands such as `cat`, `sed`,
`ls`, `find` and `head`. That would give the two Bash arms more file access than the others. Every arm now gets
`--disallowedTools` for those commands, so file access is only Read, Grep and Glob plus the arm's own CLI. A side
effect is that piping CLI output (`haya … | head`) or chaining commands is denied. That is why both `CLAUDE.md` files
say "run one command per call".

### Harness (`evals/run.ts`)

- **Isolation.** Each task × arm × repeat runs in a fresh temp copy of the sample data.
  - The copy excludes `FACTS.md`, the root READMEs, `bin/` and `obj/`.
  - Both indexes are built from that filtered copy and contain no absolute paths.
- **Headless Claude Code.** Each run is `claude -p` with:
  - `--output-format stream-json`, so tool calls and errors can be counted;
  - `--setting-sources project`, so no user hooks or settings apply;
  - `--strict-mcp-config` with no MCP servers;
  - `--disable-slash-commands`;
  - `--permission-mode dontAsk`;
  - `--max-budget-usd 1`;
  - `CLAUDE_CODE_DISABLE_AUTO_MEMORY=1`.
- **Recorded per run** (`results.jsonl`):
  - correctness (strict), `correct_containment` (the old check on the same answer), `partial` and `format_ok`;
  - cost (`total_cost_usd`);
  - tokens: input, output, cache creation and cache read;
  - turns;
  - tool calls by name and tool errors;
  - haya calls and codegraph calls.

  The full transcript goes to `raw/<task>-<arm>-<n>.jsonl`.
- **Models and runs:**

  | Model | Arms | Tasks | Repeats | Runs |
  | --- | --- | --- | ---: | ---: |
  | Sonnet 5.5 | bare, baseline, haya cli, haya cli hybrid, codegraph | all 41 | 3 | 615 |
  | Haiku 5.5 | bare, baseline, haya cli, haya cli hybrid, codegraph | all 41 | 3 | 615 |
  | Opus 5.5 | bare, baseline, haya cli | 16 architecture tasks | 1 | 48 |
  | Sonnet 5.5, H7 (`h7-sonnet`) | bare, baseline, haya cli, haya cli hybrid, codegraph | 31 non-blast tasks (L01–L15, S01–S16) | 3 | 465 |
  | Haiku 5.5, H7 (`h7-haiku`) | bare, baseline, haya cli, haya cli hybrid, codegraph | 31 non-blast tasks (L01–L15, S01–S16) | 3 | 465 |

  The two H7 rows are strict-scored reruns of the code and lookup tasks. The 615-run rows above are containment-scored
  (blast rows regraded). The blast tasks (S17–S26) were not rerun: their prompts are byte-identical and their verdicts
  are unchanged under the new scorer. Opus was not rerun and stays on the old scoring.

  The 16 Opus tasks are:
  - S01, S16 (ownership);
  - S03, S05, S07 (impact);
  - S10 (routing);
  - S17–S26 (blast radius).
- **Which runs had the shell lockdown.** The bare and baseline runs predate it. Those arms have no Bash tool, so it
  doesn't affect them. The haya cli, haya cli hybrid and codegraph arms were all run with it. In the H7 runs all five
  arms ran with it, so the mixed-run-dates caveat does not apply to those 31 tasks.
- **Eval spend:** about $48 in total before H7, including the superseded haya cli runs from before the lockdown. H7
  added $1.39 (Haiku) and $15.74 (Sonnet), summed from `cost_usd`. The Haiku figure is the first run ($1.35) plus the
  L06 rerun ($0.04); the merged `h7-haiku/results.jsonl` sums to $1.34 because the first L06 batch ($0.05) was replaced.
- **Offline retrieval check (`evals/retrieval.ts`).** This needs no agent and no LLM. It runs `find` with each task's
  prompt as the query, in lexical and hybrid mode, and scores recall@1, @5 and @10 against the expected class or app.
  It also runs 16 paraphrased queries that share no words with their target.

## Results

All numbers are means per run. Cost is the API cost reported by Claude Code. Tokens include cached reads.

**Scoring.** The first subsection is strict-scored (H7) and supersedes the Haiku and Sonnet accuracy for the 31 code and
lookup tasks. Every table after it is containment-scored (blast tasks: exact `ANSWER:` line) and is kept for the cost
and blast results, and for Opus. Where the two disagree on accuracy, trust the strict table.

### Strict scoring (H7): 31 tasks, Haiku and Sonnet

Tasks L01–L15 (localization) and S01–S16 (lookup and `via`), 5 arms × 3 repeats, 93 runs per arm and model. Zero format
failures: every answer had a valid `ANSWER:` line.

Strict accuracy against containment on the same answers (all 31 tasks):

| Model | Arm | Strict | Containment | Cost per run | Turns |
| --- | --- | ---: | ---: | ---: | ---: |
| Haiku | bare | 86% (80/93) | 97% | $0.0030 | 6.9 |
| | baseline | **100%** (93/93) | 100% | $0.0026 | 5.8 |
| | haya cli | **100%** (93/93) | 100% | $0.0025 | 6.2 |
| | haya cli hybrid | 97% (90/93) | 100% | $0.0029 | 7.9 |
| | codegraph | 96% (89/93) | 99% | $0.0035 | 6.1 |
| Sonnet | bare | 92% (86/93) | 97% | $0.0367 | 5.9 |
| | baseline | 99% (92/93) | 99% | $0.0308 | 4.6 |
| | haya cli | **100%** (93/93) | 100% | $0.0257 | 4.2 |
| | haya cli hybrid | 98% (91/93) | 98% | $0.0263 | 4.1 |
| | codegraph | 96% (89/93) | 97% | $0.0497 | 3.9 |

By task kind (strict accuracy, cost per run):

| Model | Kind | bare | baseline | haya cli | haya cli hybrid | codegraph |
| --- | --- | --- | --- | --- | --- | --- |
| Haiku | Localization (45 runs per arm) | 100% · $0.0026 | 100% · $0.0026 | 100% · $0.0028 | 96% · $0.0029 | 100% · $0.0038 |
| | System (48) | 73% · $0.0033 | 100% · $0.0026 | 100% · $0.0022 | 98% · $0.0030 | 92% · $0.0032 |
| Sonnet | Localization (45) | 100% · $0.0314 | 98% · $0.0310 | 100% · $0.0308 | 96% · $0.0314 | 93% · $0.0588 |
| | System (48) | 85% · $0.0417 | 100% · $0.0307 | 100% · $0.0210 | 100% · $0.0215 | 98% · $0.0412 |

System questions by subtype (strict accuracy; ownership is S01, S02, S16; impact is S03–S09; routing is S10–S12;
`via` is S13–S15):

| Model | Arm | Ownership | Impact | Routing | `via` |
| --- | --- | ---: | ---: | ---: | ---: |
| Haiku | bare | 33% (3/9) | 95% (20/21) | 33% (3/9) | 100% (9/9) |
| | baseline | 100% | 100% | 100% | 100% |
| | haya cli | 100% | 100% | 100% | 100% |
| | haya cli hybrid | 100% | 100% | 100% | 89% (8/9) |
| | codegraph | 100% | 81% (17/21) | 100% | 100% |
| Sonnet | bare | 67% (6/9) | 100% | 56% (5/9) | 100% |
| | baseline | 100% | 100% | 100% | 100% |
| | haya cli | 100% | 100% | 100% | 100% |
| | haya cli hybrid | 100% | 100% | 100% | 100% |
| | codegraph | 100% | 100% | 89% (8/9) | 100% |

Mean partial credit (all 31 tasks), as a check that the verdicts are not borderline:

| Model | bare | baseline | haya cli | haya cli hybrid | codegraph |
| --- | ---: | ---: | ---: | ---: | ---: |
| Haiku | 0.90 | 1.00 | 1.00 | 0.98 | 0.95 |
| Sonnet | 0.95 | 0.99 | 1.00 | 0.99 | 0.96 |

What this shows:
- **Containment overstated `bare`, and nothing else much.** The gap is 11 points on Haiku and 5 on Sonnet, almost all
  on ownership and routing tasks. Team short names occur in folder paths, so a wrong or "unknown" team still matched. For
  the annotated arms the two scorers agree within 0–3 runs.
- **The annotations help, again.** `bare` fails ownership and routing questions that the annotations answer
  (S02, S10, S12, S16). That agrees with the old finding 3.
- **haya cli is the only arm with no miss on either model.** Its lead over baseline is one run (Sonnet L09). Over
  hybrid and codegraph it is 2–4 runs. With 3 repeats on one sample that is a small margin, not evidence of better
  accuracy.
- **Cost agrees with the older runs.** On system tasks haya cli is 1.5× cheaper than baseline on Sonnet ($0.0210 against
  $0.0307) and 1.2× on Haiku ($0.0022 against $0.0026). On localization it is level on Sonnet ($0.0308 against $0.0310)
  and about 8% dearer on Haiku ($0.0028 against $0.0026). Overall mean cost per run on Sonnet is $0.0257 against $0.0308
  for baseline.
- **codegraph is still the dearest on Sonnet** ($0.0588 per localization run, against $0.0310) and has the fewest turns.
- The per-run `summary.md` in each folder prints "Indicative verdict: NO-GO". That verdict is computed over these 31
  lookup and code tasks only, where haya cli ties baseline on accuracy and uses more tokens than baseline on Haiku and
  Sonnet (48.6K against 38.0K, and 32.3K against 27.5K). It is consistent with the "no gain for code" reading and does
  not cover blast radius, where the large savings are.

### Code vs architecture

| Model | Group | Arm | Accuracy | Cost | Tokens | Turns |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| Sonnet | **Code** (54 runs per arm) | bare | 98% | $0.030 | 28.4K | 4.6 |
| | | baseline | 96% | $0.030 | 28.0K | 4.5 |
| | | haya cli | 93% | $0.030 | 33.8K | 4.4 |
| | | haya cli hybrid | 98% | $0.033 | 35.5K | 4.6 |
| | | codegraph | 93% | $0.057 | 48.4K | 3.9 |
| | **Architecture** (69 per arm) | bare | 96% | $0.088 | 90.9K | 10.7 |
| | | baseline | 97% | $0.071 | 59.7K | 7.3 |
| | | haya cli | **100%** | **$0.021** | **29.3K** | **3.8** |
| | | haya cli hybrid | **100%** | **$0.022** | **29.4K** | **3.7** |
| | | codegraph | 93% | $0.088 | 83.0K | 7.1 |
| Haiku | **Code** (54) | bare | 100% | $0.0023 | 37.1K | 5.3 |
| | | baseline | 100% | $0.0023 | 34.8K | 5.1 |
| | | haya cli | 100% | $0.0027 | 52.7K | 6.6 |
| | | haya cli hybrid | 100% | $0.0029 | 55.9K | 6.6 |
| | | codegraph | 98% | $0.0032 | 50.0K | 5.2 |
| | **Architecture** (69) | bare | 88% | $0.0125 | 272.8K | 15.3 |
| | | baseline | 100% | $0.0093 | 159.3K | 10.1 |
| | | haya cli | 99% | **$0.0028** | **62.0K** | **7.3** |
| | | haya cli hybrid | 96% | **$0.0024** | **52.0K** | **6.0** |
| | | codegraph | 96% | $0.0086 | 152.3K | 11.5 |
| Opus | **Architecture subset** (16) | bare | 94% | $0.303 | 187.7K | 15.3 |
| | | baseline | 100% | $0.232 | 120.3K | 9.4 |
| | | haya cli | 100% | **$0.067** | **44.4K** | **5.2** |

How each arm compares with baseline on cost:

| Model | haya cli, code | haya cli, architecture | hybrid, code | hybrid, architecture | codegraph, code | codegraph, architecture |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Sonnet | +2% | 3.4× cheaper | +10% | 3.3× cheaper | +91% | +23% |
| Haiku | +17% | 3.3× cheaper | +26% | 3.9× cheaper | +39% | −8% |
| Opus | — | 3.5× cheaper | — | — | — | — |

### Architecture by question type

Sonnet and Haiku cover all architecture tasks at 3 repeats. Opus covers its 16-task subset at 1 repeat.

| Question type | Model | Arm | Accuracy | Cost | Tokens | Turns |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| **Lookup** (ownership, impact, routing) | Haiku | bare | 97% | $0.0032 | 47.3K | 7.1 |
| | | baseline | 100% | $0.0027 | 37.2K | 5.8 |
| | | haya cli | 100% | $0.0026 | 57.3K | 7.1 |
| | | haya cli hybrid | 92% | $0.0021 | 45.3K | 5.2 |
| | | codegraph | 97% | $0.0032 | 48.3K | 6.3 |
| | Sonnet | bare | 92% | $0.037 | 32.2K | 6.1 |
| | | baseline | 100% | $0.030 | 25.4K | 4.6 |
| | | haya cli | 100% | $0.020 | 27.4K | 3.7 |
| | | haya cli hybrid | 100% | $0.022 | 29.8K | 3.8 |
| | | codegraph | 92% | $0.055 | 41.9K | 4.1 |
| | Opus | bare | 83% | $0.144 | 59.5K | 8.3 |
| | | baseline | 100% | $0.080 | 28.0K | 5.5 |
| | | haya cli | 100% | $0.075 | 45.5K | 5.3 |
| **Blast radius, dependency reading** | Haiku | bare | 83% | $0.0180 | 384.0K | 19.6 |
| | | baseline | 100% | $0.0153 | 247.7K | 14.4 |
| | | haya cli | 94% | **$0.0034** | **70.6K** | **8.5** |
| | | haya cli hybrid | 100% | **$0.0034** | **69.0K** | **8.7** |
| | | codegraph | 100% | $0.0131 | 248.2K | 17.7 |
| | Sonnet | bare | 100% | $0.122 | 125.2K | 13.6 |
| | | baseline | 100% | $0.100 | 87.2K | 10.9 |
| | | haya cli | 100% | **$0.021** | **32.5K** | **4.1** |
| | | haya cli hybrid | 100% | **$0.021** | **29.2K** | **3.6** |
| | | codegraph | 100% | $0.105 | 117.4K | 10.3 |
| | Opus | bare | 100% | $0.295 | 188.3K | 16.2 |
| | | baseline | 100% | $0.276 | 167.4K | 11.5 |
| | | haya cli | 100% | **$0.056** | **42.1K** | **5.0** |
| **Blast radius, event chain** | Haiku | bare | 67% | $0.0343 | 838.6K | 35.8 |
| | | baseline | 100% | $0.0220 | 423.6K | 17.8 |
| | | haya cli | 100% | **$0.0027** | **64.2K** | **6.2** |
| | | haya cli hybrid | 100% | **$0.0023** | **48.7K** | **4.8** |
| | | codegraph | 83% | $0.0193 | 346.5K | 19.3 |
| | Sonnet | bare | 100% | $0.200 | 230.0K | 21.2 |
| | | baseline | 83% | $0.162 | 130.1K | 10.8 |
| | | haya cli | 100% | **$0.023** | **30.4K** | **4.0** |
| | | haya cli hybrid | 100% | **$0.022** | **28.4K** | **3.5** |
| | | codegraph | 83% | $0.167 | 165.3K | 12.2 |
| | Opus | bare | 100% | $0.554 | 379.2K | 24.3 |
| | | baseline | 100% | $0.394 | 187.8K | 12.0 |
| | | haya cli | 100% | **$0.071** | **46.4K** | **5.3** |

How much cheaper haya cli is than baseline:

| Model | Lookup | Blast radius | Event chain |
| --- | ---: | ---: | ---: |
| Haiku | 1.0× | 4.5× | 8.1× |
| Sonnet | 1.5× | 4.7× | 7.2× |
| Opus | 1.1× | 5.0× | 5.6× |

### Code by question type

| Group | Model | bare | baseline | haya cli | haya cli hybrid | codegraph |
| --- | --- | --- | --- | --- | --- | --- |
| Localization, literal (4 tasks) | Sonnet | 100% · $0.033 | 100% · $0.031 | 75% · $0.029 | 100% · $0.036 | 100% · $0.055 |
| | Haiku | 100% · $0.0025 | 100% · $0.0024 | 100% · $0.0022 | 100% · $0.0026 | 100% · $0.0037 |
| Localization, vocabulary mismatch (11) | Sonnet | 97% · $0.031 | 94% · $0.031 | 97% · $0.032 | 97% · $0.033 | 88% · $0.062 |
| | Haiku | 100% · $0.0024 | 100% · $0.0023 | 100% · $0.0028 | 100% · $0.0030 | 97% · $0.0031 |
| `via` chains (3) | Sonnet | 100% · $0.025 | 100% · $0.023 | 100% · $0.026 | 100% · $0.028 | 100% · $0.039 (2.8 turns) |
| | Haiku | 100% · $0.0017 | 100% · $0.0018 | 100% · $0.0025 | 100% · $0.0027 | 100% · $0.0031 |

Each cell is accuracy · cost.

### Offline retrieval: lexical vs hybrid `find`

Run with `evals/retrieval.ts`. The query is the full task prompt. A hit means the expected class, or the expected app
or anything inside it, is in the top 1, 5 or 10 results.

| Group | Queries | lexical @1 / @5 / @10 | hybrid @1 / @5 / @10 |
| --- | ---: | --- | --- |
| Code, literal | 4 | 0 / 25 / 25% | 0 / 25 / 50% |
| Code, vocabulary mismatch | 11 | 9 / 18 / 18% | **18 / 45 / 55%** |
| Architecture (lookup tasks) | 13 | 31 / 46 / 85% | 31 / 62 / 77% |
| Paraphrased questions | 16 | 0 / 31 / 31% | **25 / 63 / 63%** |
| All | 44 | 11 / 32 / 43% | 23 / 55 / 64% |

- Hybrid is worse on three architecture queries. S03 drops out of the top 10; S08 is missed by both modes; S02
  slips from rank 1 to 2.
- The paraphrases were written by someone who knew the corpus, so treat that row as a probe rather than evidence.

Index build: lexical takes 33 s and 7.3 MB; hybrid takes 35 s and 11.1 MB. The 32 MB embedding model is downloaded
once into a per-user folder, not into the index.

These numbers use the prompts from before H7. H7 trimmed the localization prompts (and tightened L02, L06 and L07), so a
rerun now gives lower code rows for `find` (literal 0 / 0 / 0% lexical; vocabulary mismatch 18 / 27 / 45% hybrid).
The architecture and paraphrase rows are unchanged. The old script on the old prompts reproduces the table above.

**ferret against `find`, at file level.** ferret 0.2.0 is a full-text search
tool with ranked lexical (BM25), semantic and hybrid modes. To compare it with `find`, a hit is the expected file
(localization), or any file in the target app's folder (architecture and paraphrases). A `find` type hit counts by its
source file, and a `find` app hit counts when it is the target app. The corpus is the agent's copy of the sample (no
`FACTS.md` or READMEs), and the prompts are the current H7 ones.

| Group | Queries | `find` lexical | `find` hybrid | ferret `--lex` | ferret `--sem` | ferret `--hybrid` |
| --- | ---: | --- | --- | --- | --- | --- |
| Code, literal | 4 | 0 / 0 / 0% | 0 / 0 / 50% | 0 / 75 / 75% | 0 / **100 / 100%** | 0 / 75 / 75% |
| Code, vocabulary mismatch | 11 | 9 / 18 / 18% | 27 / 27 / 55% | 9 / 55 / 55% | **45 / 73 / 82%** | 45 / 55 / 73% |
| Architecture (lookup tasks) | 13 | 31 / 46 / 85% | 31 / 62 / 77% | 46 / 69 / 85% | 31 / 62 / 77% | 38 / 69 / 92% |
| Paraphrased questions | 16 | 0 / 31 / 31% | 25 / 63 / 63% | 25 / 44 / 63% | 38 / 69 / 81% | 38 / 56 / 63% |
| All | 44 | 11 / 30 / 41% | 25 / 48 / 64% | 25 / 57 / 68% | **34 / 70 / 82%** | 36 / 61 / 75% |

Values are recall @1 / @5 / @10.

- **On code, ferret ranks far better than `find`.** `find` indexes types and their responsibilities, not method bodies
  or comments, so the file that holds the rule is rarely in its top 5 (2–3 of 15). ferret `--sem` has it in the top 5
  for 12 of 15, and `--lex` for 9.
- **Decoys are a ranking problem too.**
  - `--lex` ranks `PaymentGateway/Options.cs` first for L03, and the target `CardRouter.cs` is not in its top 10.
  - For L06, `--lex` misses `Variants.cs`, and `--sem` puts the call site `ImageService.cs` first, with the target
    4th.

  These are the same confusions the agents made in H7.
- **For architecture questions, `find` and ferret are about level.** The file-level rule here is generous (any file in
  the app counts). The architecture tasks are answered by `impact`, `neighbours` and the annotations, not by search.
- The queries are the full questions. An agent writes shorter keyword queries, where `--lex` may do better than it does
  here.

Index build for ferret: 8.3 s for lexical and semantic together (lexical alone is about 0.3 s), 2.9 MB.

### Routing by question type, and three `haya query` fixes

Two new arms on all 41 tasks × 3 (Haiku, `routed-haiku`), then `cli-routed` again after the haya fixes below
(`routed-haiku-fixes`). Strict scoring. The comparison rows are `h7-haiku` (31 tasks) and `blast-haiku-rescored`
(blast). Cost is per run.

**Routing works, but on its own does not cut code cost.** `cli-routed` made 0 haya calls on code questions and about 6
on architecture questions, and was 123/123 correct. `cli-routed-sem` was 119/123: L03 × 3 picked the decoy
`PaymentGateway/Options.cs` (`CardOptions.NetworkHoldDays`), L11 × 1 named `DeliveryEstimator`, the same decoys the
offline ferret check ranks high. It cost no less than `cli-routed`, so it was dropped.

| Questions | baseline | cli | cli-routed | cli-routed-sem |
| --- | --- | --- | --- | --- |
| Code (45 runs) | 45/45 · $0.0026 · 39k | 45/45 · $0.0028 · 48k | 45/45 · $0.0028 · 49k | 41/45 · $0.0028 · 53k |
| Lookup (39) | 39/39 · $0.0028 · 38k | 39/39 · $0.0021 · 48k | 39/39 · $0.0024 · 47k | 39/39 · $0.0028 · 53k |
| Blast (30) | 30/30 · $0.018 · 318k | 29/30 · $0.0031 · 68k (v2) | 30/30 · $0.0028 · 62k | 30/30 · $0.0028 · 67k |

Each cell is correct · cost per run · tokens.

**Where the cost goes.** Weighting by price (cache reads 0.1×, cache writes 1.25×, output 5× the input price), a
cli-routed code run is about 47% cache writes, 35% output and 18% cache reads. The "tokens" column is mostly cheap cache
reads. The first-turn context is 5.7K tokens for baseline and bare and 7.6–7.8K for every arm with Bash; the ~1.5K
Bash tool definition, paid on every turn, explains the code-question gap. haya output is already the smallest per call
(about 370 tokens, against 500 for Read, 750 for Grep, 850 for ferret `--sem` and 1,700 for codegraph), so trimming it
is a small lever.

**What the extra haya calls were.** Replaying every haya command in the routed transcripts:
- **`find` hid apps behind their own types.** `find OrderService` listed 20 types of that app and never the app.
  `find OrderService --kind app` did not return it at all: `find` took Ferret's top `(offset + limit) × 5` = 100
  documents and filtered by kind afterwards, and the app's ~100 types outranked it. Agents retried `find` in 37 of
  60 architecture runs (54 extra calls).
- **No lifecycle search.** Lifecycle was not in the indexed documents and there was no filter. On S16 ("which apps
  are deprecated?") routing made things worse: told to use haya for architecture, 4 of 6 runs called `get` on every
  app, 60–70 calls and up to $0.024 per run, 13% of the whole run's cost. The `cli` arm had grepped for
  `Lifecycle = "deprecated"` instead.
- **`impact` gave no reason.** It listed apps by hop without the link that pulls each in, and agents checked it with
  2.3 `neighbours` calls per blast run on average (17 on one S18 run).

**The fixes** (`afc18e3`, see ADR021 Consequences):
- `find` filters over the whole ranking, lists exact name or id matches first (systems and apps before types, added
  even when the lexical window missed them), takes `--lifecycle`, and needs no terms when a filter is given.
  Lifecycle and tier are in the indexed documents; app lines show a non-production lifecycle (`SupplierFeed
  [deprecated]`).
- `impact` prints the reason per app: `needs LedgerService "Post reversal"`, or with `--through-events`
  `consumes OrderEvents "Consume orders" from OrderService`. The affected sets, hops and teams are unchanged for all
  52 apps in both modes.
- `evals/arms/cli-routed/CLAUDE.md` mentions `--lifecycle` and the impact reasons. The offline replay predicted that
  34 of the 37 `find` retry runs would get the right id in the top 3 of the first call; S16's first call now returns
  exactly the two deprecated apps.

**cli-routed on Haiku, before and after the fixes:**

| Questions | Correct | Cost | Tokens | Turns | haya calls |
| --- | --- | --- | --- | --- | --- |
| Lookup (39 runs) | 39/39 → 39/39 | $0.0024 → **$0.0013** | 47k → 28k | 7.5 → 3.3 | 6.4 → 2.3 |
| of which S16 (3) | 3/3 → 3/3 | $0.0128 → $0.0006 | 197k → 16k | 51 → 2 | 48 → 1 |
| Lookup without S16 (36) | 36/36 → 36/36 | $0.0015 → $0.0014 | 34k → 29k | 3.9 → 3.4 | 2.9 → 2.4 |
| Blast (30) | 30/30 → 30/30 | $0.0028 → **$0.0020** | 62k → 38k | 6.9 → 4.1 | 5.9 → 3.1 |
| `via` (9) | 9/9 → 9/9 | $0.0027 → $0.0026 | 49k → 43k | 5.1 → 5.1 | 0.8 → 0.8 |
| Code (45) | 45/45 → 45/45 | $0.0028 → $0.0029 | 49k → 48k | 5.6 → 5.5 | 0 → 0 |

The whole 123-run set cost $0.328 before and $0.265 after. Against baseline, routed haya is now about half the cost on
lookup questions and about 9× cheaper on blast radius, at the same accuracy. S16 and blast are clear effects; the code
and `via` differences are within noise at 3 repeats.

**cli-routed on Sonnet, with the fixes** (`routed-sonnet-fixes`, 123 runs, $3.13). There is no routed Sonnet run
before the fixes, so this compares with haya cli and baseline (`h7-sonnet`; blast from `v2-sonnet` and
`blast-sonnet-rescored`):

| Questions | baseline | haya cli (before the fixes) | cli-routed (with the fixes) |
| --- | --- | --- | --- |
| Code (45 runs) | 44/45 · $0.0310 · 30k · 4.7 turns | 45/45 · $0.0308 · 36k · 4.6 | 42/45 · $0.0347 · 39k · 4.4 |
| Lookup (39) | 39/39 · $0.0322 · 26k · 4.6 | 39/39 · $0.0203 · 30k · 3.8 | 39/39 · **$0.0173** · 23k · 2.9 |
| of which S16 (3) | | | 3/3 · $0.0100 · 14k · 2.0 |
| `via` (9) | 9/9 · $0.0243 · 20k · 3.9 | 9/9 · $0.0240 · 27k · 3.9 | 9/9 · $0.0288 · 30k · 4.0 |
| Blast (30) | 28/30 · $0.125 · 104k · 10.8 | 30/30 · $0.0219 · 32k · 4.0 | 30/30 · **$0.0210** · 25k · 3.0 |

Each cell is correct · cost per run · tokens · turns.

- **Architecture: the gains hold on Sonnet, smaller than on Haiku.** Lookups are 15% cheaper than haya cli and 46%
  cheaper than baseline. Blast is about level with haya cli in cost (−4%) but takes a turn less and 23% fewer tokens;
  Sonnet already made few checking calls (3.0 haya calls before, 2.0 now). S16 takes one haya call.
- **Code: routing hurts on Sonnet.** 42/45 against 45/45 for haya cli. L09 × 2 named the decoy
  `AuthApi/Options.cs` (`LockoutOptions.MaxFailures`; baseline also missed it once), and L04 × 1 named
  `LedgerDb/Roles.cs`. Cost is 12% over baseline and 13% over haya cli. Haya cli is level with baseline on Sonnet
  because `find` sometimes lands on the right type in one call (L05, L13, L15 are 24–45% cheaper with it than baseline); routing
  forbids that and leaves only the Bash overhead.
- **`via` costs 20% more than haya cli,** within the noise of 9 runs.


### Without routing: the original wording plus the fixes ("cli v3")

Routing removed the haya calls Sonnet made on code questions (0.8 per run under the original `cli` wording). Two more
`cli` texts, both with the fixed haya, separate the wording from the fixes:
- **guided** (`cli-guided-*`): the `cli-routed` text without the ban: "Code: use Grep, Glob and Read. `haya query find
  <name>` can also jump straight to a named class."
- **cli v3** (`cli-v3-*`, now `evals/arms/cli/CLAUDE.md`): the original text ("`haya query` answers questions about
  the architecture and the code … when you do not know where something is"), plus `--lifecycle`, filters without
  terms, and the impact reasons. Nothing else changed.

A same-day Sonnet baseline on the 15 code tasks (`baseline-code-sonnet-sameday`, $1.48) checks for drift since the
`h7-sonnet` baseline.

**Sonnet** (correct · cost per run · haya calls per run):

| Questions | baseline | haya cli (before the fixes) | cli-routed | guided | cli v3 |
| --- | --- | --- | --- | --- | --- |
| Code (45 runs) | 44/45 · $0.0310 (same day: 45/45 · $0.0330) | 45/45 · $0.0308 · 0.8 | 42/45 · $0.0347 · 0 | 42/45 · $0.0344 · 0.1 | 43/45 · **$0.0308** · 0.8 |
| Lookup (39) | 39/39 · $0.0322 | 39/39 · $0.0203 | 39/39 · $0.0173 | 39/39 · $0.0176 | 39/39 · **$0.0170** |
| `via` (9) | 9/9 · $0.0243 | 9/9 · $0.0240 | 9/9 · $0.0288 | 9/9 · $0.0263 | 9/9 · **$0.0235** |
| Blast (30) | 28/30 · $0.125 | 30/30 · $0.0219 | 30/30 · $0.0210 | 30/30 · $0.0212 | 30/30 · **$0.0209** |

**Haiku:**

| Questions | baseline | haya cli (before the fixes) | cli-routed | guided | cli v3 |
| --- | --- | --- | --- | --- | --- |
| Code (45) | 45/45 · $0.0026 | 45/45 · $0.0028 · 1.3 | 45/45 · $0.0029 · 0 | 44/45 · $0.0028 · 0.2 | 45/45 · $0.0028 · 1.1 |
| Lookup (39) | 39/39 · $0.0028 | 39/39 · $0.0021 | 39/39 · **$0.0013** | 39/39 · $0.0017 | 39/39 · $0.0018 |
| `via` (9) | 9/9 · $0.0019 | 9/9 · $0.0025 | 9/9 · $0.0026 | 8/9 · $0.0023 | 9/9 · $0.0025 |
| Blast (30) | 30/30 · $0.0180 | 29/30 · $0.0031 | 30/30 · **$0.0020** | 30/30 · $0.0021 | 30/30 · $0.0026 |

**Opus**, the 16 architecture tasks of `arch-opus` × 1 (`cli-v3-opus`, $0.92). Older Opus rows are containment-scored;
every run in all four sets is correct, so that does not matter here.

| Opus | Lookup (6 runs) | Blast (10 runs) |
| --- | --- | --- |
| baseline (`arch-opus`) | 6/6 · $0.080 · 5.5 turns | 10/10 · $0.323 · 11.7 turns |
| haya cli before the lockdown (`arch-opus`) | 6/6 · $0.084 · 4.5 turns | 10/10 · $0.106 · 6.3 turns |
| haya cli (`v2-opus-cli`) | 6/6 · $0.074 · 5.3 turns | 10/10 · $0.062 · 5.1 turns |
| cli v3 | 6/6 · **$0.058** · 3.7 turns | 10/10 · **$0.057** · 4.4 turns |

- **The wording, not the ban, moved Sonnet off haya for code.** Under "pick the tool by the kind of question" Sonnet
  made 0–0.1 haya calls per code run, with or without the ban, and code cost 11–12% over baseline. With the original
  wording it is back to 0.8 calls and $0.0308, level with the old haya cli and 7% under the same-day baseline.
- **The fixes, not the routing, carry the architecture savings on Sonnet and Opus.** cli v3 matches or beats
  cli-routed on every Sonnet architecture group. Opus lookups are 22% cheaper than its previous haya cli run, and now
  clearly under baseline (they were level before); blast is 8% cheaper, as Opus already made few checking calls.
- **Haiku is the exception.** Without the routing nudge it makes more haya calls on blast questions (5.0 against
  3.1) and pays $0.0026 against $0.0020, still 7× under baseline and under the old haya cli ($0.0031).
- **Code accuracy differences are decoys.** Every Sonnet miss across these runs is on L03, L04, L09 or L11, the tasks
  with a planted lookalike (`PaymentGateway/Options.cs`, `AuthApi/Options.cs`, `DeliveryEstimator`). Baseline missed
  L09 once in `h7-sonnet` and none in the same-day run; cli v3 missed L03 and L11 once each. At 45 runs, 0–3
  misses is within the spread between runs of the same setup.
- **Same-day drift:** baseline code cost 6% more than in `h7-sonnet` ($0.0330 against $0.0310), about the size of the
  differences between the cli texts on code. Read single-digit code-cost differences as noise.

### Tool use and errors

| Model | Arm | CLI calls per run | Tool errors per run | Main error causes |
| --- | --- | ---: | ---: | --- |
| Sonnet | haya cli | 2.0 | 0.10 | a few attempts at `grep` through Bash |
| | haya cli hybrid | 1.9 | 0.09 | as haya cli |
| | codegraph | 1.6 | 0.47 | `ls` and `grep` through Bash (denied); 6 `codegraph query` calls with too many arguments |
| Haiku | haya cli | 4.3 | 0.20 | `--edges calls` (not a valid kind); `find` with no terms |
| | haya cli hybrid | 3.5 | 0.22 | as haya cli |
| | codegraph | 2.5 | 0.46 | 18 `codegraph query` calls with too many arguments; `ls`/`find` through Bash |
| Opus | haya cli | 3.4 | 0.00 | none |

Mean size of one codegraph result: about 10,500 characters on Sonnet and 5,200 on Haiku. A haya cli result is
typically 1–3K characters.

### Failures

These are the containment-scored runs. The strict H7 failures are in the next subsection.

| Model | Failures (task/arm × count) | Cause |
| --- | --- | --- |
| all | S16/bare (Sonnet × 3, Haiku × 1, Opus × 1) | "Which apps are deprecated?" Lifecycle exists only in `[Meta]`, so this can't be answered once the annotations are stripped. Expected. |
| Sonnet | S25/baseline × 2 | Event-chain blast for StockDb. It added `OrderEvents` (a queue) as a 14th app. Defensible, but not the model's answer. |
| Sonnet | L02/haya cli × 3, L04/haya cli × 1 | Localization: it named a near-miss class. L02 also failed in the earlier haya cli runs. |
| Sonnet | L04/codegraph × 3, L13/codegraph, S04/codegraph × 3, S23/codegraph, S24/codegraph | Localization near-misses. On S04 (impact) and the event chains, it got the set of affected apps wrong. |
| Sonnet | L09/baseline × 2, L09/bare | Localization near-miss. |
| Haiku | bare × 7 on blast (S17, S19, S22, S23, S25, S26 × 2) | Missed or extra apps on long walks. Jaccard 0.95–0.97. |
| Haiku | S18/haya cli, S23/codegraph, S25/codegraph, L11/codegraph, S04/codegraph | One-off near-misses. |
| Haiku | S16/haya cli hybrid × 3 | "Which apps are deprecated?" answered "none". See [finding 7](#7-hybrid-search-better-ranking-little-agent-gain-and-a-new-failure-mode). |
| Sonnet | L11/haya cli hybrid × 1 | Localization near-miss. |

### Failures in the strict H7 runs

Each failure was read by hand. All were genuine model errors, not scorer artefacts. The one scorer fix after the runs
(system ids such as `sys:twilio` are accepted like app ids in `external=`) turned one Sonnet row, S11/haya cli hybrid #3,
to correct. A `bare` answer with a parenthetical (`team=Warehouse (inferred from folder)`) is deliberately left failing.

| Model | Failures (task/arm × count) | Cause |
| --- | --- | --- |
| both | S10, S12, S16/bare (S10, S12: Haiku × 3 each, Sonnet × 2 each; S16 × 3 each) | `team=unknown`, or a team guessed from a folder name. S16 answered `apps=none`, or listed every `[Obsolete]` app after saying none. Containment passed the first two because the team short name occurs in a folder path. |
| Haiku | S02/bare × 3, S08/bare × 1 | Same cause. |
| Sonnet | L04/codegraph × 3 | Named the client `LedgerDbClient.Insert` instead of `LedgerDb.Migrations`. |
| Sonnet | L09/baseline × 1, L09/haya cli hybrid × 2 | Picked the decoy `LockoutOptions.MaxFailures` instead of `LoginAttemptTracker`. |
| Sonnet | S11/codegraph × 1 | Named system Notifications instead of app SmsGateway. |
| Haiku | S04/codegraph × 3, S03/codegraph × 1 | `apps=none`: it read OrderService as the class, not the app. |
| Haiku | L03/haya cli hybrid × 1 | Picked the decoy `NetworkHoldDays`. |
| Haiku | L10/haya cli hybrid × 1 | Gave the call site `SmsGateway.Send`, not the rule. |
| Haiku | S15/haya cli hybrid × 1 | Added an extra element to the chain. |

Haiku `bare` therefore has 13 misses, Sonnet `bare` 7; the other arms 0–4 each.

## Findings

### 1. Code questions: neither tool beats grep on this sample

- Grep is the baseline to beat inside a codebase, as the research predicted (SWE-Explore). On 50 apps and 26K lines,
  every arm finds the code, including the vocabulary-mismatch questions.
- **haya cli now costs about the same as grep on Sonnet** (+2%, down from +13% before the shell lockdown) **and 17%
  more on Haiku.**
  - It calls `find` about once per code question, which adds little.
  - `find` is lexical over names and responsibilities, so it rarely finds something grep misses.
- **codegraph uses the fewest turns but costs the most.**
  - On Sonnet code questions it takes 3.9 turns, against 4.5 for baseline, but costs $0.057 against $0.030.
  - Each `explore` call returns about 10K characters of source, so it trades turns for tokens.
  - It doesn't index comments, which shows on vocabulary-mismatch questions: 88% on Sonnet, against 94% for baseline.
- **Hybrid search in `find` doesn't change this.** Sonnet code accuracy rises from 93% to 98%, entirely from one task
  (L02) that lexical failed every time. It costs 8% more, and Haiku sees no change. See finding 7.
- **Strict rescoring (H7) leaves this unchanged.** Localization accuracy is 93–100% for every arm on both models, and
  the misses are decoys and call-site-versus-rule confusions (see Failures), spread across arms. haya cli costs
  $0.0308 against $0.0310 for baseline on Sonnet (-1%) and $0.0028 against $0.0026 on Haiku (about +8%). `bare` is as
  accurate as baseline on localization (100% on both models), so annotations do nothing for code location either.
  The differences are 0–3 runs out of 45.
- **Semantic search over code (phase 2) would only make sense if larger codebases show misses.** This sample shows
  none.

### 2. Architecture questions: the index pays off, about 3.4× on every model

- **haya cli is 3.3–3.5× cheaper than baseline on Haiku, Sonnet and Opus,** with equal or better accuracy.
- **Its cost stays roughly flat as questions get harder:**
  - Sonnet: $0.020–0.023 per question, from lookup to event chain. Baseline goes from $0.030 to $0.162.
  - Opus: $0.056–0.075. Baseline goes from $0.080 to $0.394.
- **One `impact` call replaces a multi-turn walk.** Without it, answering a blast-radius question takes 11–36 turns of
  reading collaborators app by app.
- **The gain is smallest on single-fact lookups** such as "who owns X". The answer sits in one `[Meta]` attribute
  that grep finds in one or two calls. On Haiku and Opus, haya cli costs about the same as baseline there.

### 3. Accuracy comes from the annotations; cost comes from the index

| Model | bare → baseline (annotations added) | baseline → haya cli (index added) |
| --- | --- | --- |
| Haiku | Accuracy 88% → 100% on architecture, and 67% → 100% on event chains. Tokens 273K → 159K. | Accuracy unchanged. Cost 3.3× lower. |
| Sonnet | Accuracy 96% → 97%. bare already reconstructs the architecture from code, config and READMEs, at 1.5× the tokens. | Event chains 83% → 100%. Cost 3.4× lower. |
| Opus | Accuracy 94% → 100%. The only miss is S16, which can't be answered without annotations. | Accuracy unchanged. Cost 3.5× lower. |

H7 (strict scoring, Haiku and Sonnet) reproduces the `bare` to `baseline` step on ownership and routing questions:
`bare` is 33% on Haiku and 56–67% on Sonnet there, against 100% with annotations. The strict `bare` totals are 86%
(Haiku) and 92% (Sonnet), lower than the containment-scored 88% and 96% architecture figures above, which also include
blast tasks. The bigger drop is from the scorer, not the model: containment passed team guesses.

The annotations make the answers checkable: they record the owner, the lifecycle, and which app talks to which. The
index makes those answers cheap.

### 4. Model size: accuracy helps cheap models, cost helps expensive ones

- **Haiku gains accuracy and robustness.** Without annotations it reads up to 840K tokens a question and still gets
  event chains wrong a third of the time.
- **Sonnet and Opus reach the right answer without help,** but pay for it in turns and tokens.
- **The relative saving is about the same on all three models,** so the absolute saving grows with model price. On
  architecture questions haya cli saves about $0.0065 per question on Haiku, $0.05 on Sonnet and $0.17 on Opus. On
  Opus event-chain questions it saves $0.32.
- **Correction to an earlier reading.** Before the shell lockdown, the Opus saving looked narrower, at 2.4×. Opus was
  chaining commands (`haya … ; echo ---; haya …`, `| head`) and double-checking with `neighbours`. Told to run one
  command per call, it went from 0.31 tool errors per run to 0 and from $0.098 to $0.067, which gives 3.5×.

### 5. Tool surface: weaker models misuse flags

- **Haiku's haya cli errors are mostly flag misuse.**
  - It passes `--edges calls`, but the valid kind is `collaborates`.
  - It calls `find` with no terms.
- **Haiku also makes more calls than Sonnet:** 4.3 per run against 2.0. One outlier is S16 ("which apps are
  deprecated?"): there Haiku calls `get` on apps one by one, averaging 12 calls, because no query filters by
  lifecycle.
- **codegraph shows the same pattern.** Haiku made 18 `codegraph query` calls with too many arguments.
- **Cheap fixes:**
  - accept aliases such as `calls` and `uses` for `--edges`;
  - add a lifecycle and tier filter to `find`;
  - give clear "did you mean" errors.
  - Separately, fix the typo in the `find` error message ("Search terms are is required").

### 6. Event-driven coupling is a model gap

- A `[Collaborator]` has no publish or consume direction. `impact --through-events` infers it with a publish-verb
  heuristic on the data description. That works on this sample but is fragile.
- The same ambiguity is why the blast task had to be asked in two readings, and why a capable model (Sonnet baseline
  on S25) can give a defensible answer that differs from Haya's.
- A field such as `Interaction = Publishes | Consumes | Calls` would make the event-chain reading exact.

### 7. Hybrid search: better ranking, little agent gain, and a new failure mode

- **Offline, hybrid ranks clearly better on mismatched vocabulary.** The target is in the top 5 for 45% of
  vocabulary-mismatch prompts, against 18% with lexical search, and for 63% of paraphrased prompts, against 31%.
- **Agents barely notice.**

  | Model | Code questions | Architecture questions |
  | --- | --- | --- |
  | Sonnet | 98% vs 93%, from L02 alone; +8% cost | no change |
  | Haiku | no change; +7% cost | 96% vs 99%; −14% cost and fewer turns |

  Agents already work around lexical misses by grepping and trying other terms, and most code answers sit within
  grep's reach on a codebase this small.
- **Semantic search never says "no match", and weaker models trust what it returns.** On S16 ("which apps are
  deprecated?"), Haiku failed all 3 hybrid runs:
  - Lexical `find deprecated` returns "No matches". That pushes Haiku to `get` each app or to grep, and it finds the
    two deprecated apps.
  - Hybrid returns plausible-looking results with legacy-sounding names (`SearchIndexer`, `OldQuerySyntax`,
    `LegacyUrls`). Haiku checked them, saw that they weren't deprecated, and concluded that no app is.
- **The root cause is a Haya gap that hybrid exposes.** The entity documents that `find` searches include name,
  responsibilities, owner, system and collaborators, but not lifecycle, tier, app kind or tech. So `deprecated` can't
  match any app in either mode. Adding these fields matters more than the ranking mode.
- **Verdict:** keep lexical as the default and hybrid as an option. Revisit it on a real estate, where business
  language and code names differ more than in this sample.

### 8. Agent cost follows the number of calls, and the calls follow gaps in the tool

- **Verbosity was the wrong target.** haya output is the smallest of any tool the agents call. What cost money was
  turns: each turn re-reads the ~8K prefix and adds output tokens.
- **Each extra turn traced back to a gap an agent could not see:** a ranking bug that hid apps, a missing filter, and
  output that did not say why. Fixing them took Haiku's blast runs from 5.9 to 3.1 haya calls and S16 from 48 to 1.
  Replaying transcripts against a fixed CLI predicted this offline, at no LLM cost.
- **Routing instructions amplify tool gaps.** "Use haya for architecture" was right for 12 of 13 lookup tasks, but on
  S16 it made agents brute-force the index instead of grepping. Guidance only helps when the tool can answer.
- **Code questions keep a fixed overhead from the Bash tool definition** (~1.5K tokens per turn, ~10% of a Haiku code
  run). An MCP tool with a small schema is the remaining lever there.
- **Describe the tool, do not route by question type.** "Pick the tool by the kind of question" made Sonnet stop
  using `find` on code even without a ban, and code cost 11–12% more. The original wording ("answers questions about
  the architecture and the code") plus the fixes gave the cheapest result on Sonnet and Opus. Only Haiku's blast
  questions were cheaper with routing.

### Against the go/no-go rule

The rule from the research doc: continue if the Haya arm matches baseline correctness with clearly fewer tokens or
turns, or answers system questions the baseline gets wrong.

| | Matches accuracy | Clearly fewer tokens and turns | Answers what baseline misses | Result |
| --- | --- | --- | --- | --- |
| Architecture, all models | yes (99–100%) | yes (2–3× fewer tokens, about 2× fewer turns) | yes (Sonnet, event chains) | **GO** |
| Code, Sonnet and Haiku | yes (within noise) | no (more tokens, the same turns) | no | **NO-GO** |

Under strict scoring (H7, 31 lookup and code tasks) the first column is stronger for haya cli: 100% on both models,
with baseline at 100% (Haiku) and 99% (Sonnet). The other two columns do not change for those tasks. The verdict stands.

## Related work: codegraph

[codegraph](https://github.com/colbymchenry/codegraph) (v1.6.2, MIT) is the closest public tool we found. We read its
README, design docs and schema, then added it as an eval arm.

**What it is:**
- A tree-sitter graph of symbols and edges in SQLite with FTS5 search.
- About 34 languages, including C#.
- Edges: calls, imports, extends, implements, references, routes and others.
- Delivered as an MCP server with one default tool, `codegraph_explore`, which takes a natural-language question and
  returns the relevant source, the call paths between symbols and a blast-radius summary. A CLI mirrors it.
- A file watcher re-indexes incrementally.
- Its "semantic" branding is not backed by embeddings in the schema we read. Search is lexical plus graph expansion.

**Its own benchmark:**
- Coverage: 7 OSS repos, one architecture question each, Opus, 4 runs per arm.
- It reports cost, tokens and tool calls (44% cheaper, 62% fewer tokens), but no answer-accuracy scoring.
- It concedes no gain where discovery is already cheap.
- Its questions ("how does X work") are closer to our code category than to our architecture questions.

**On our sample:**

| | codegraph | Haya |
| --- | --- | --- |
| Index build | 1.6 s | about 35 s |
| Index contents | 8,292 symbols and 13,877 edges, `.cs` files only | 2,189 entities and 4,903 links |
| Code questions vs baseline | about 2× the cost on Sonnet (+39% on Haiku); fewest turns | about the same cost on Sonnet; +17% on Haiku |
| Architecture questions vs baseline | about the same cost and accuracy | 3.3–3.5× cheaper |
| Missing | owners, teams, apps and systems; its `impact` is symbol-level and doesn't cross app boundaries declared only as HTTP or queue collaborators | a code-level call graph |
| Indexes comments and config | no | no |

**The two tools are complementary.** codegraph serves the code layer, Haya serves the system layer, and neither
replaces grep for locating code on a repo this size.

**Worth borrowing:**
1. **One loose entry point.** codegraph exposes one tool by default because, they say, a menu leads to mis-picks. A
   `haya ask "<question>"` that routes internally could cut Haiku's flag misuse. Test it as an arm.
2. **Read parity over forced routing.** They tested a hook that denied Read; agents routed around it and made twice
   as many calls. They fixed it by making the tool's output as good as Read. For us this supports leaving code
   questions to grep.
3. **Output budgets.** A hard byte budget, secondary files reduced to skeletons, and no repeats within a session.
   Useful for `neighbours` and `impact` on larger graphs. Their own roughly 10K-character results are the
   counter-example here.
4. **Staleness checks.** A hash or mtime check against the index at query time, with a warning or a re-index.
5. **Eval practice.** They block the competitor tool in the control arm and count contaminated runs. Our shell
   lockdown does the same job.

## Threats to validity

- **Small sample.**
  - 50 apps and 26K lines (about 500 lines per app) is small enough for grep to be strong.
  - Larger, noisier estates should favour both indexes and hybrid search, but that is untested.
  - The architecture saving should hold or grow with size, because Haya's answers stay at 1–2K tokens while blind
    exploration grows with the code.
  - The annotations match the code exactly, by construction.
- **Synthetic tasks.**
  - The tasks were written from `FACTS.md` and the describe files by the same process that built the sample.
  - There are no end-to-end tickets yet; the research doc planned about 10.
- **Repeats.**
  - Sonnet and Haiku ran 3 repeats per task and arm. Opus ran 1, so its numbers are indicative.
  - In H7 each arm has 93 runs per model. The gaps between annotated arms are 0–4 runs, so treat them as ties.
  - Accuracy differences of a few points are within noise. For example, haya cli's 75% on Sonnet's 4 literal
    localization tasks comes from one task failing 3 times.
- **Mixed run dates.**
  - The bare and baseline arms ran before the shell lockdown; haya cli and codegraph ran after it. (Not for the 31 H7
    tasks: all five arms ran with the lockdown.)
  - The lockdown only changes arms that have Bash, so the comparison holds. But the haya cli and codegraph arms also
    carry an extra "one command per call" line in `CLAUDE.md`.
- **The scorer changed mid-study, twice.**
  - The first blast-radius runs were graded by containment and gave false negatives. They were regraded with
    `--rescore` (`blast-*-rescored`, `bare-*-rescored`).
  - The blast rows in `system-*/summary.md` use the old grading; ignore them.
  - H7 replaced containment with strict `ANSWER:` lines for the 31 non-blast tasks, and only Haiku and Sonnet were rerun
    (`h7-*`). All older Haiku and Sonnet runs, and all Opus runs, are `scoring: legacy`: the containment verdict is
    kept, and a heuristic preview is used only to find flips. Of 153 preview flips, about 30 were read by hand: real
    containment misgrades (a `bare` team that matched a folder path, S16 `none`, L07 naming a call site) plus preview
    noise. So the older tables in this doc are containment-scored and can overstate `bare`. Opus results were not
    rerun.
  - One scorer fix came after the H7 runs (`sys:` ids accepted in `external=`). It flipped one Sonnet row. The
    parenthetical `bare` answers that still fail are a judgement call, and cost `bare` a few runs.
- **Prompts changed during H7.** L02 and L07 were tightened before the runs, and L06 after the first Haiku run (6 of 15
  answers named the call site `ImageService.Resize` instead of `WidthLadder.Snap`; L06 was rerun on Haiku and merged).
  The question was ambiguous between the rule and its call site. L02, L06 and L07 are therefore not comparable with
  pre-H7 runs. The blast prompts are byte-identical.
- **The `CLAUDE.md` text shapes behaviour.**
  - "Use it when you do not know where something is" sends code questions to the tool.
  - The architecture gains depend on the agent knowing that `impact` exists.
- **codegraph is tested off its home ground.**
  - It ran as a CLI with our `CLAUDE.md`, not as an MCP server with its own server instructions.
  - It ran on one C# sample.
  - The MCP setup might steer agents differently.
- **Content vs delivery was not measured.** The `static` arm (the same facts as YAML files) only ran in an early
  smoke test. We can't yet say how much of the haya cli gain comes from the CLI and how much from the pre-digested
  content.
- **Hybrid timing.** Ferret keys its index cache to the folder path, so the first hybrid `find` in each fresh work
  folder re-embeds the 2,189 documents. That costs about 3 s of wall time and 29 s of CPU. It affects
  `duration_ms` only, not cost or tokens, which is why this doc compares cost and tokens rather than seconds.
- **Retrieval probe.** The paraphrased queries in `retrieval.ts` were written by someone who knew the corpus.
- **Caching.** Cache reads dominate tokens. Cost figures account for this; token counts overstate the difference in
  uncached work.
- **One harness and one model family:** Claude Code with Claude models only.

## Next steps

Done: **the `find`, lifecycle and `impact` fixes, and routing by question type** (see Results), on Haiku, Sonnet and
Opus. The `cli` arm keeps its original wording plus the new options ("cli v3"); routing is not adopted.

Done: **H7, strict `ANSWER:`-line scoring for the 31 non-blast tasks.** Result: haya cli is the only arm at 100% on both
models, `bare` drops to 86% (Haiku) and 92% (Sonnet) from 97%, and the code-versus-architecture conclusions hold.

In rough order of value:

1. **Try a dedicated haya tool (MCP) instead of `Bash(haya *)`** (Q17). The Bash tool definition adds ~1.5K tokens to
   every turn; it is the remaining code-question overhead on Haiku and the main cost the haya arms carry that
   baseline does not.
2. **Index app kind and tech in the entity documents** (lifecycle and tier are done, and S16 now takes one call).
   Rerun S16 with hybrid to confirm the semantic failure mode is gone.
3. **Harden the CLI for weaker models:**
   - `--edges` aliases;
   - a tier filter on `find` (the lifecycle filter is done);
   - "did you mean" errors;
   - fix the `find` error message typo;
   - possibly a single `haya ask` entry point, tested as its own arm;
   - in hybrid mode, mark results that only the semantic ranker found, so agents don't take them as answers.
4. **Run the `static` arm on all models** to separate content from delivery, and add Opus repeats.
5. **Add publish and consume direction to `[Collaborator]`.** This makes event-chain impact exact, and helps diagrams
   too.
6. **Wrap the CLI as an MCP server** now that the query shape is validated, and add the Bun side. `Index.fs` is
   already Fable-safe.
7. **Test on a real multi-repo estate with end-to-end tickets,** with codegraph alongside Haya and both search modes,
   before considering phase 2 semantic search over code.
8. **Fix the harness index race.** Parallel runs crash Roslyn when they build the Haya index from the same solutions.
   Build once and share the index.
9. **Fix the bug where annotated C# `record`s are not found.** `Roslyn.findClassesWithAttribute` matches only class
   declarations. Noted in ADR021.

## Reproducing

Results are git-ignored and exist only in the local checkout, under `evals/results/<run>/`.

| Run folder | Model | Contents | Used here |
| --- | --- | --- | --- |
| `loc-sonnet`, `loc-haiku` | Sonnet, Haiku | L01–L15 × bare, baseline, cli × 3 | bare, baseline |
| `system-sonnet`, `system-haiku` | Sonnet, Haiku | S01–S22 × baseline, cli × 3 | baseline for S01–S16 |
| `blast-sonnet-rescored`, `blast-haiku-rescored` | Sonnet, Haiku | S17–S26 × baseline, cli × 3 (transcripts are in the unrescored folders) | baseline for S17–S26 |
| `bare-sonnet-rescored`, `bare-haiku-rescored` | Sonnet, Haiku | S01–S26 × bare × 3 | bare |
| `v2-sonnet`, `v2-haiku` | Sonnet, Haiku | all 41 × haya cli, codegraph × 3, with the shell lockdown | haya cli, codegraph |
| `arch-opus` | Opus | 16 architecture tasks × bare, baseline, cli × 1 | bare, baseline |
| `v2-opus-cli` | Opus | 16 architecture tasks × haya cli × 1, with the shell lockdown | haya cli |
| `v2-sonnet-hybrid`, `v2-haiku-hybrid` | Sonnet, Haiku | all 41 × haya cli hybrid × 3, with the shell lockdown | haya cli hybrid |
| `h7-sonnet`, `h7-haiku` | Sonnet, Haiku | the 31 non-blast tasks (L01–L15, S01–S16) × bare, baseline, cli, cli-hybrid, codegraph × 3, strict-scored, all with the shell lockdown | the strict H7 section |
| `h7-haiku-l06` | Haiku | L06 rerun after its prompt was tightened; merged into `h7-haiku` | (merged) |
| `routed-haiku` | Haiku | all 41 × cli-routed, cli-routed-sem × 3, before the haya fixes | routing section |
| `routed-haiku-fixes` | Haiku | all 41 × cli-routed × 3, after the haya fixes (`afc18e3`) | routing section |
| `routed-sonnet-fixes` | Sonnet | all 41 × cli-routed × 3, after the haya fixes | routing section |
| `cli-guided-haiku`, `cli-guided-sonnet` | Haiku, Sonnet | all 41 × cli × 3 with the routing text minus the ban (that `CLAUDE.md` was never committed: it is `evals/arms/cli-routed/CLAUDE.md` with the code line quoted in the cli v3 section and "Then read the source for the exact code." restored) | "guided" in the cli v3 section |
| `cli-v3-haiku`, `cli-v3-sonnet` | Haiku, Sonnet | all 41 × cli × 3: original wording plus the new options (`106995f`) | cli v3 section |
| `cli-v3-opus` | Opus | the 16 `arch-opus` tasks × cli × 1, as above | cli v3 section |
| `baseline-code-sonnet-sameday` | Sonnet | L01–L15 × baseline × 3, the same day as `cli-v3-sonnet` | cli v3 section |

The cli rows in `loc-*`, `system-*`, `blast-*` and `arch-opus` are from before the shell lockdown and are superseded.

```bash
dotnet build src/Haya.Tool
for s in evals/sample-data/*/; do dotnet build "$s$(basename $s).sln"; done
mise install github:colbymchenry/codegraph@1.6.2                           # for the codegraph arm
bun evals/run.ts --validate && bun evals/run.ts --selftest
bun evals/retrieval.ts                                                      # offline lexical vs hybrid recall, no LLM
bun evals/run.ts --tasks all --arms bare,baseline,cli,cli-hybrid,codegraph --repeats 3 --model claude-sonnet-5-5 --out evals/results/<name>
bun evals/run.ts --rescore evals/results/<name>     # regrade old runs with the current scorer (legacy rows keep their containment verdict)
# H7: 31 non-blast tasks, strict scoring (<31 ids> = L01..L15,S01..S16)
bun evals/run.ts --tasks <31 ids> --arms bare,baseline,cli,cli-hybrid,codegraph --repeats 3 --model claude-haiku-5-5 --out evals/results/h7-haiku
bun evals/run.ts --tasks <31 ids> --arms bare,baseline,cli,cli-hybrid,codegraph --repeats 3 --model claude-sonnet-5-5 --out evals/results/h7-sonnet
# Routing and haya fixes
bun evals/run.ts --tasks all --arms cli-routed,cli-routed-sem --repeats 3 --model claude-haiku-5-5 --out evals/results/routed-haiku
bun evals/run.ts --tasks all --arms cli-routed --repeats 3 --model claude-haiku-5-5 --out evals/results/routed-haiku-fixes
bun evals/run.ts --tasks all --arms cli-routed --repeats 3 --model claude-sonnet-5-5 --out evals/results/routed-sonnet-fixes
bun evals/run.ts --tasks all --arms cli --repeats 3 --model claude-sonnet-5-5 --out evals/results/cli-v3-sonnet   # and haiku
bun evals/run.ts --tasks S01,S16,S03,S05,S07,S10,S17,S18,S19,S20,S21,S22,S23,S24,S25,S26 --arms cli --repeats 1 --model claude-opus-5-5 --out evals/results/cli-v3-opus
bun evals/run.ts --tasks L01,L02,L03,L04,L05,L06,L07,L08,L09,L10,L11,L12,L13,L14,L15 --arms baseline --repeats 3 --model claude-sonnet-5-5 --out evals/results/baseline-code-sonnet-sameday
```

Start parallel runs one after another, not at the same instant: concurrent Haya index builds crash. See
`evals/README.md` for flags, the exact `claude` command line and the cost warning.

## Notes: improvement points from the PoC

Everything we noticed while building and running the PoC, grouped by where the fix belongs. Status is
**done** (on the branch), **open**, or **idea** (untested).

### Haya query CLI (agent-facing)

| # | Point | Evidence | Status |
| --- | --- | --- | --- |
| Q1 | `--edges` without a value failed | Haiku passed `--edges` with no kind and got errors | done: the value is optional |
| Q2 | Accept edge-kind aliases (`calls`, `uses` → `collaborates`) | Haiku: `Unknown edge kind 'calls'`, the main source of its 0.20 tool errors per run | open |
| Q3 | Fix the `find` error message "Search terms are is required" | `src/Haya.Tool/Cli.fs:567`; seen in Haiku runs | done (also "An entity id is is required", and `--help` on every subcommand now prints its usage) |
| Q4 | "Did you mean" errors for unknown ids, kinds and flags | Errors cost a turn each; weaker models retry blindly | open |
| Q5 | Filter `find` by lifecycle and tier (and other `[Meta]` fields) | Haiku made 12 `get` calls per run on S16 ("which apps are deprecated?"); routed runs up to 70 | done for lifecycle (`--lifecycle`; lifecycle and tier searchable); tier filter open |
| Q6 | Slim the query output and `CLAUDE.md` | cli `CLAUDE.md` is 162 words; Haiku cli sessions still carry about 55–60K tokens | open (deferred) |
| Q7 | Measure Haya output bytes per session | Needed to target Q6 and an output budget; codegraph's 5–10K-character results show what an unbudgeted tool costs | open |
| Q8 | Output budget: hard cap, skeletons for secondary items, no repeats within a session | Borrowed from codegraph's design docs | idea |
| Q9 | One loose entry point, `haya ask "<question>"`, routing to find/neighbours/impact | codegraph exposes one tool to avoid mis-picks; would target Haiku's flag misuse | idea, test as an arm |
| Q10 | Say in the output that `impact` is complete, so agents don't re-verify it with `neighbours` | Opus double-checked `impact` before the lockdown; Haiku made 2.3 checking calls per blast run | done: each app shows the link that pulls it in (5.9 → 3.1 haya calls per blast run) |
| Q16 | `find` filtered after a 100-document window, so `--kind app` missed apps outranked by their own types; no exact-name priority | `find OrderService --kind app` did not return OrderService; retries in 37 of 60 routed architecture runs | done: filters before the cut, exact matches first |
| Q17 | A dedicated haya tool (MCP) instead of `Bash(haya *)` | The Bash tool definition adds ~1.5K tokens to every turn: the remaining code-question overhead | open |
| Q11 | Staleness check at query time (source mtime or hash vs the index), with a warning or re-index | Index is rebuilt only with `--refresh` or when missing | open |
| Q12 | MCP wrapper over the same queries | The CLI shape is now validated | open (planned) |
| Q13 | Bun side: wire `query` to `Index.ofGraph` | `.NET` only today; `Index.fs` is Fable-safe | open (tracked gap) |
| Q14 | Hybrid search: `haya index --search hybrid`, `find --mode` | Better offline ranking (top 5 for vocabulary mismatch: 18% → 45%); roughly neutral for agents | done (experimental; lexical stays the default) |
| Q15 | In hybrid mode, flag results that only the semantic ranker found (by source, not by score) | Semantic search never says "no match"; Haiku trusted weak matches on S16 and answered "none" | idea |

### Haya model and analysis

| # | Point | Evidence | Status |
| --- | --- | --- | --- |
| M1 | Add a publish/consume/call direction to `[Collaborator]` (e.g. `Interaction = Publishes \| Consumes \| Calls`) | `impact --through-events` relies on a publish-verb heuristic; the blast task needed two readings; Sonnet's S25 answer differed defensibly | open |
| M2 | Provenance on links: declared (annotation) vs inferred (type graph, heuristic) | codegraph stores provenance per edge; would make M1's heuristic visible | idea |
| M3 | Find annotated C# `record`s | `Roslyn.findClassesWithAttribute` matches only class declarations; found while building the sample; noted in ADR021 | open |
| M4 | Index build speed and incremental updates | Haya takes about 35 s for 50 solutions; codegraph builds its index in 1.6 s and syncs incrementally | open |
| M5 | Decide whether queues and databases count as "apps" in blast radius | Sonnet listed `OrderEvents` (a queue) as an affected app on S25 | open |
| M6 | Consider a tree-sitter code layer for TypeScript, with the attribute model layered on top | codegraph covers about 34 languages this way | idea |
| M7 | Put lifecycle, tier, app kind and tech in the entity documents `find` searches (`Index.document`) | `find deprecated` has no match in either mode; this caused the hybrid S16 failures and Haiku's 12 `get` calls on S16 | open |

### Agent guidance (`CLAUDE.md` for the haya cli arm)

| # | Point | Evidence | Status |
| --- | --- | --- | --- |
| G1 | Steer by question type: Haya for apps, teams, owners, dependencies and impact; grep for code | haya cli adds 0–17% cost on code questions with no accuracy gain | open |
| G2 | "Run one command per call" | Chained and piped commands were denied; adding the line took Opus from 0.31 tool errors per run to 0 and its cost from $0.098 to $0.067 | done |
| G3 | Keep it short | A guiding principle from the research (AGENTS.md files added more than 20% cost) | open, see Q6 |

### Eval harness (`evals/run.ts`)

| # | Point | Evidence | Status |
| --- | --- | --- | --- |
| H1 | Exact scoring for blast radius: a strict `ANSWER:` line | Containment scoring failed correct answers that mentioned excluded apps in prose | done |
| H2 | `--rescore` to regrade old runs, with a heuristic for answers without an `ANSWER:` line | Needed after H1 | done |
| H3 | Normalise team names ("Billing" = "Billing team") | The bare arm scored 0% on blast radius for that reason alone | done |
| H4 | Shell lockdown: deny read-only shell commands in every arm | `dontAsk` auto-approved `cat`, `sed`, `ls` and the like for the Bash arms, in 0–50% of runs depending on the folder | done |
| H5 | Fix the index race: build the Haya index once and share it between parallel runs | Concurrent builds crash Roslyn (`ImmutableArray` default instance); it cost three failed starts | open |
| H6 | Move the analysis scripts into `evals/` (code vs architecture split, per-subtype tables, error classification, CLI output sizes) | They live in the session scratchpad (`all.ts`, `errs.ts`); `summary.md` doesn't show the code vs architecture split | open |
| H7 | Exact scoring for more task types | `check: all/any` was containment: it passed answers with extra items and failed answers that used other names | done: strict `ANSWER:` line for the 31 non-blast tasks; Haiku and Sonnet rerun, Opus and older runs stay legacy |
| H8 | Keep a compact, committed record of results (`results.jsonl` and `summary.md`, no transcripts) | `evals/results/` is git-ignored, 193 MB, and exists only on one machine | open |
| H9 | Clean up or label stale result folders | `subset-haiku` predates the bulked-up sample; blast rows in `system-*` use the old scorer; cli rows before `v2-*` predate the lockdown; every pre-`h7-*` Haiku and Sonnet folder is containment-scored (legacy) | open |
| H10 | Count contaminated runs (an arm using a tool it shouldn't) and measure the persistent-context footprint per arm | codegraph's benchmark practice | idea |
| H11 | Check the Claude sign-in before long runs | The CLI warned the sign-in expires within days; an expiry mid-run would fail it. `claude setup-token` suits unattended jobs | open |
| H12 | Estimate cost before each run and cap it | `--max-budget` caps per run only; the whole PoC cost about $48 | open |
| H13 | Avoid re-embedding per work dir in the hybrid arm (or report wall time separately) | Ferret keys its cache to the folder path; each fresh copy re-embeds 2,189 docs (about 3 s wall, 29 s CPU) | open |

### Eval design

| # | Point | Evidence | Status |
| --- | --- | --- | --- |
| D1 | Run the `static` arm on all models | Content vs delivery is unmeasured | open |
| D2 | 3 repeats for Opus, and a strict-scored rerun | Opus has 1 repeat and legacy (containment) scoring; its numbers are indicative | open |
| D3 | Test on a real multi-repo estate, with end-to-end tickets | 50 apps and 26K lines favour grep; tasks are synthetic | open |
| D4 | Run codegraph as an MCP server with its own instructions | We tested it as a CLI with our `CLAUDE.md`, off its home ground | open |
| D5 | Ask ambiguous questions in each reading separately | Done for blast radius (dependency vs event chain) after the first runs scored poorly for definitional reasons | done |
| D6 | Keep a `bare` arm with annotations stripped | It separates what the annotations give from what the index gives (finding 3) | done |
| D7 | Rerun dependent arms when the sample data changes | The first Haiku results went stale when the sample data was bulked up | done (lesson) |
| D8 | Check retrieval offline before paying for agent runs | `evals/retrieval.ts` measured the ranking difference for free; the agent runs then showed it mostly doesn't carry through | done |
| D9 | Add queries that need a "none" or "all" answer, and queries over `[Meta]` fields | S16 was the only such task, and it exposed both M7 and the hybrid failure mode. Strict scoring now grades `none` as the empty set, and S16 still fails for `bare` (both models) | open |

### Working process

| # | Point | Evidence | Status |
| --- | --- | --- | --- |
| P1 | Check subagent output against a gate, not its report | One subagent skipped the JavaScript apps; another changed FraudCheck's tech to ".NET 10", which `check.ts` caught | lesson |
| P2 | Brief subagents with the gate command and send failures back to the same agent | The Ordering bulk-up stopped at 2.4×; sent back, it reached about 3.8× | lesson |
| P3 | Don't run dependent steps as parallel tool calls | The index copy and the run that needed it started together, and the run built its own index and crashed | lesson |
| P4 | Read the failures before trusting a number | Most "failures" in the first blast runs were scoring artefacts (H1, H3) | lesson |
| P5 | Keep instructions and docs concise | Noted for `CLAUDE.md` and skills; see Q6 and G3 | open |
| P6 | Verify that a new mode is actually in effect, not just configured | Checked that the default `find` ranking in the hybrid index matched `--mode hybrid` and differed from lexical | lesson |
