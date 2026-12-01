# Eval tiers: baseline of the explore commands, and what went wrong on the way

Status: results record, 2026-11-30 to 2026-12-01, branch `poc/evals-baseline` (not merged). Companion to
[agent-code-context-results.md](agent-code-context-results.md) (the PoC evals), [agent-tool-use-and-cli-vs-mcp.md](agent-tool-use-and-cli-vs-mcp.md)
(what the MCP server should be) and `evals/README.md` (how the harness works). The result files are archived in
`evals/results-archive/`; the raw transcripts stay in the git-ignored `evals/results/` on the machine that ran them.

## Why this exists

The PoC eval set was saturated: `baseline` and `cli` scored about 100% on all 41 tasks, and `bare` failed only on facts that exist
only in the annotations. That cannot show whether an MCP server or a new search feature helps or hurts. The goal was a baseline of
the current explore commands (`haya find`, `haya app|system|owner|type show|uses|used-by|impact|ls`) on a task set hard enough that
accuracy drops, so a later change can be compared at a known difficulty.

## What was built (the commits on `poc/evals-baseline`, see `git log main..poc/evals-baseline`)

- The PoC harness restored from `poc/agent-code-context`, with the `cli` arm moved to the current commands and the `.haya/cache`
  (built once with `haya cache build`, which also removes the old parallel-run Roslyn race). The hybrid and routed arms were dropped
  with `haya query` and the Ferret search they depended on.
- Three difficulty tiers (`--tiers easy,medium,hard`): easy is the original 41 tasks unchanged; medium 16 tasks; hard 44 tasks
  (H01-H22 architecture, HC01-HC22 code). Per-tier summaries, and `count` and `value` answer formats.
- Independent ground truth: `arch-check.ts` (answers from the describe files), `code-check.ts` (answers from the sample code), the
  old `blast-check.ts`, and `run.ts --validate` over all of them. 40 new tasks, plus planted code, config and facts in the existing
  sample apps with the architecture graph unchanged (`sample-data/check.ts` still passes for all nine systems).
- `retrieval.ts` ported to `haya find` and `haya cache` (offline, no agent, no cost).

## Results

All figures are strict `ANSWER:`-line accuracy. N is small, so read patterns, not single cells. "Valid" means the prompt has not
changed since the run (see [What went wrong](#what-went-wrong)).

### Cost

| Run | Model | Runs | Cost |
| --- | --- | ---: | ---: |
| Smoke (4 tasks, 3 arms) | Haiku 5.5 | 12 | $0.07 |
| Pilot, medium and hard tiers (40 tasks, 3 arms, 3 repeats) | Haiku 5.5 | 360 | $3.61 |
| Probe, the 20 new hard tasks (1 repeat) | Sonnet 5.5 | 60 | $5.86 |
| Opus probe 1 (9 hardest candidates) | Opus 5.5 | 27 | $6.73 |
| Opus probe 2 (reworded and untested tasks) | Opus 5.5 | 66 | $11.73 |
| Opus probe 3 (H02, H15, H17 with clarified prompts) | Opus 5.5 | 9 | $4.20 |
| **Total** | | | **about $32** |

Mean cost per run by arm: Haiku about $0.003-0.01; Sonnet `bare` $0.12, `baseline` $0.11, `cli` $0.06; Opus `bare` $0.27, `baseline`
$0.22, `cli` $0.25 (the Opus runs were the hardest tasks, so these are high). The `cli` arm uses fewer turns on questions one command
answers: S23 (blast radius) took one `haya app impact` call at about 1/20th of the cost of the other arms.

### Haiku pilot (medium and hard, 3 repeats, rescored)

| Arm | Medium | Hard (HC10 excluded) |
| --- | ---: | ---: |
| bare | 30/48 (63%) | 45/69 (65%) |
| baseline | 44/48 (92%) | 59/69 (86%) |
| cli | 47/48 (98%) | 60/69 (87%) |

22 of the 40 tasks were 100% in every arm (23 after the HC12 correction; kept as a floor), 16 discriminated, and HC10 was dropped from the count because it was reworded afterwards. `bare` fails on annotation-only facts (owner, tier,
lifecycle, kind) and often declines to answer, which counts as a format failure (10 in 360). Two runs ended with "no result message".

### Sonnet probe (the 20 new hard tasks, 1 repeat)

| Arm | Architecture | Code | Overall |
| --- | ---: | ---: | ---: |
| bare | 3/10 | 9/10 | 13/20 |
| baseline | 8/10 | 9/10 | 18/20 |
| cli | 9/10 | 8/10 | 18/20 |

The new code tasks were mostly solved by every arm (the arithmetic, boundary and ordering traps did not fool Sonnet).

### Opus on the hard tier (30 of 44 tasks with a valid run, 1 repeat)

| Arm | Overall | Architecture | Code |
| --- | ---: | ---: | ---: |
| bare | 22/30 (73%) | 6/13 (46%) | 16/17 (94%) |
| baseline | 28/30 (93%) | 11/13 (85%) | 17/17 (100%) |
| **cli** | **30/30 (100%)** | **13/13 (100%)** | **17/17 (100%)** |

Misses: `bare` H02, H06, H07, H13, H18, H19, H22, HC16 (mostly annotation-only facts); `baseline` H07 and H13 (one app missing from
each set); `cli` none. The 14 hard tasks without a valid Opus run (mostly H01-H12 and HC01-HC12, which Haiku and Sonnet already
solved) were not run on Opus.

**The goal was every arm below 100% on Opus for the hard tier. It is met for `bare` and `baseline` and not for `cli`:** with
Opus, the Haya CLI solves every hard task that can be validated. Making `cli` fail needs harder architecture tasks (the graph is shallow,
longest chain 6 apps), or the finding can be reported as it stands.

### Retrieval baseline (`bun evals/retrieval.ts`, 48 queries, recall@5, no agent, no cost)

`haya find` returns results grouped by kind and caps types at 5, so recall is measured to k=5. Entity level (haya only):

| Group | n | lexical | hybrid |
| --- | ---: | ---: | ---: |
| localization, literal | 4 | 0% | 0% |
| localization, vocabulary mismatch | 11 | 18% | 18% |
| code-tier `location` | 4 | 50% | 50% |
| architecture | 13 | 100% | 100% |
| paraphrase | 16 | 31% | 81% |
| all | 48 | 46% | 63% |

File level, all 48 queries, recall@5: haya lexical 46%, haya hybrid 65%, ferret `--lex` 56%, `--sem` 73%, `--hybrid` 67%. `find`
is reliable for architecture questions and weak at finding a class by behaviour; hybrid helps paraphrases a lot. This is a new
baseline: the command and result shape changed, so it is not comparable with the PoC numbers.

## What went wrong

Every one of these was found by checking a failure that all arms shared, not by the accuracy table. They are recorded because the
same mistakes are easy to repeat when writing tasks.

1. **Scorer false negatives.** `value` answers such as "250 invoices" (against `250 items`) and "3057 euro cents" were marked wrong
   (HC07, HC13). A count noun or noun phrase after a number is now ignored; only measurement units must match.
2. **HC12 had the wrong expected answer.** The planted `ProductPager` clamps to 40 but nothing calls it. The real path is
   MobileBff asking CatalogApi for 50 and CatalogApi's original `Paging.Clamp` capping at 48, so 48 is right and every arm of every
   model had it. I had called the task fair without checking that the planted code was wired in.
3. **Planted code is not called by anything**, so questions phrased as runtime behaviour were ambiguous (HC10, then HC01, HC05, HC11,
   HC14, HC20, HC04, HC09, MC03). An audit of the 30 code tasks against the original code found, for example, that the original
   `ReturnsApi` client makes one call with no retry, the original checkout menu is built per country, the original `WeightSets.V3`
   has 3 features, and the landing page has no cache. The prompts now ask what the code declares or computes; expected answers
   are unchanged. Rule: before planting a fact, grep the app's original code and config for a competing definition.
4. **`TaxEngine` and `LegacyErp` are not apps but look like them.** They are collaborators with no entry of their own
   (`relationship: Internal`, system Ordering, no owner) and Haya shows them as nodes. Counting them changes the answers of H02, H11,
   H15 and H17 (H17: 122 against 128 with both, 127 with `TaxEngine`, 123 with `LegacyErp`; Opus answered 128 and 123). The four
   prompts now say they are not apps, and `arch-check.ts --validate` fails if a task's answer depends on them and its prompt does not
   say so.
5. **Technology differs between the code and the describe files for 16 apps** (`.NET 10` in the C# sample, Node.js/Next.js/React in
   the org-explorer describe files, which describe the TypeScript twin). Kept on purpose; the code is the source of truth for
   technology and no task uses `tech`.
6. **Overspend.** The Opus calibration cap was $15; the three Opus runs cost $22.66. The third run's guard was $4 and it ended at
   $4.20 because the last run finished before the guard polled.

## Decisions made with the owner

- Evals live on a separate branch, `poc/evals-baseline`, created on request (the usual rule is to work on the current branch).
- Three tiers; sample data may be extended inside existing apps as long as the architecture (attributes, projects, dependencies) is
  unchanged. The describe files stay as they are; the tasks must be consistent with them and with the code.
- Every question must be answerable from the data Haya holds, at least in theory, even where no command exposes it yet. For code
  questions it is enough that Haya's data (a type, its file and line, a member) points at the file where the answer is; the answer
  itself may be in the code. `arch-check.ts --from-cache` and `code-check.ts --from-cache` prove it against a real cache.
- The success criterion is accuracy below 100% for every arm over the hard tier on Opus; about 80% for `baseline` on the
  architecture questions is acceptable.

## Known gaps and next steps

- **`cli` is at 100% on Opus.** Either write harder architecture tasks (wider exact answers, joins across several attributes where a
  command shows only part) or accept it. The 14 unrun hard tasks could still produce a miss.
- **No full 3-repeat baseline on Sonnet or Opus**, and N=1 everywhere on Opus. A full N=1 Opus run over the remaining 14 hard tasks would
  cost about $8-12.
- **The MCP spike is next** (see `agent-tool-use-and-cli-vs-mcp.md`): four tools (`find`, `show`, `uses`/`used-by`, `impact`) taking names,
  with a completeness statement, compared as an `mcp` arm against the `cli` arm on the same tiers. The cost, turns and
  `bare`/`baseline` gap are where it can show a difference, since accuracy has little headroom for `cli`.
- **Not fixed:** annotated C# `record`s are not found (`Roslyn.findClassesWithAttribute` matches only classes); `--fuzzy` is not built;
  Haya.Bun has no query verbs; `static` and `codegraph` arms were not rerun.

## Reproducing

```bash
dotnet build src/Haya.Tool
bun evals/run.ts --validate && bun evals/run.ts --selftest
# build a cache once and prove the answers hold against Haya's own data:
(cd evals/sample-data && dotnet ../../src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll cache build --cache /tmp/c $(ls -d */*/*.sln | grep -v '^Stubs' | grep -v '^Analytics/Analytics.sln'))
bun evals/arch-check.ts --validate --from-cache /tmp/c && bun evals/code-check.ts --validate --from-cache /tmp/c
bun evals/run.ts --tiers medium,hard --arms bare,baseline,cli --repeats 3 --model claude-haiku-5-5 --out evals/results/pilot-haiku
```
