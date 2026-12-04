# `haya mcp` against the CLI: eval results

Status: results record, 2026-12-01 to 2026-12-04, main; follow-up at the end. Companion to [eval-tiers-results.md](eval-tiers-results.md) (the tier
baseline this builds on), [agent-tool-use-and-cli-vs-mcp.md](agent-tool-use-and-cli-vs-mcp.md) (the hypothesis) and
[ADR026](../docs/adr/ADR026-mcp-server.md) (the server). Raw transcripts stay in the git-ignored `evals/results/` on the machine
that ran them (`smoke-mcp*`, `calibrate-h23-32`, `mcp-h23-32`, `mcp-h23-32b`, `pilot-b`).

## Result in one paragraph

Two results, in time order. **First pass (Haiku 5.5, 70 tasks, before the tool fixes):** the `mcp` arm (four tools, names as input, no
Bash) was not better than `cli`: cost per run 8-20% higher, turns level, hard accuracy about 1.6 tasks lower, every confidence
interval including zero. **After the fixes (list-all `find`, ids without the kind prefix, ambiguity fixes), re-run on Haiku and
Sonnet 5.5:** accuracy is level or better, tool errors fell from about 0.5 to 0-0.1 per run, and `mcp` needs fewer turns: -12.5%
(H23-H32, Haiku), -23.9% (40-task pilot slice, Haiku, CI excludes zero) and -31.0% (30 tasks, Sonnet, 1 repeat, CI excludes
zero). Cost per run is 10-17% lower on Haiku and level on Sonnet (CI includes zero). The go bar (accuracy non-inferior and cost or
turns at least 20% lower) is met on the pilot slice and, on turns, on Sonnet. It is not met on H23-H32. The samples are small and the
Sonnet and pilot task sets are partly chosen from earlier movers, so read it as "a real turn saving on long walks, no cost saving
yet on Sonnet", not as a settled benefit. The first-pass numbers are kept below as the record of what the fixes changed. Opus was
not run.

## What was compared

- `cli`: Read, Grep, Glob, and Bash limited to `haya ...`; the `haya` wrapper reads a cache built once and kept **outside** the
  work dir (`HAYA_CACHE__PATH`).
- `mcp`: Read, Grep, Glob and `mcp__haya__find|show|relations|impact`, **no Bash tool at all**; the same cache, the same
  `CLAUDE.md` facts in intent terms. The server is `haya mcp` (ADR026), started through a wrapper that logs its stderr.
- Same tasks, same model (`claude-haiku-5-5`), strict `ANSWER:` scoring, 3 repeats, per-task means paired by `compare.ts` with a
  bootstrap CI over tasks (fixed seed, 2000 resamples).

**Confound, in the `cli` arm's favour or against it, not removable:** `mcp` carries no Bash tool definition (about 1.5K tokens per
turn less than `cli`). That is part of the hypothesis, but it means a cost gap cannot be put down to the tool design alone. Even
with that head start `mcp` was not cheaper.

## Runs and cost

| Run | Arms | Runs | Cost |
| --- | --- | ---: | ---: |
| Smoke, 4 tasks | `cli`, `mcp` | 8 (+1 re-run) | $0.023 |
| Calibration of H23-H32 | `bare`, `baseline`, `cli` | 90 | $2.653 |
| Stage A, H23-H32 | `mcp` | 30 | $0.367 |
| Stage A re-run on the fixed server | `mcp` | 30 | $0.406 |
| Stage B pilot, 60 tasks | `mcp`, `cli` | 360 | $1.774 |
| **Total** | | **518** | **about $5.2** |

Three stage B runs have no cost record (no result message), so the true total is slightly higher. The cap was $15; the calibration
cost three times its estimate ($0.9) because the new hard tasks make `bare` search for facts that are not in the code (34 turns
per run). No Opus run was made.

## Results

### H23-H32 (10 new whole-graph architecture tasks), Haiku, 3 repeats

`cli` runs are from the calibration; `mcp` is the re-run on the fixed server.

| | `cli` | `mcp` | difference |
| --- | ---: | ---: | --- |
| tasks right (mean of 10) | 8.7 | 9.0 | not worse |
| cost per run | $0.0112 | $0.0135 | +20.4%, CI [-0.000, 0.006] |
| turns per run | 43.8 | 45.6 | +4.0%, CI [-7.8, 8.3] |

`bare` scored 1 of 30 and `baseline` 28 of 30 on the same tasks, so the tasks discriminate by arm. They are whole-graph questions
(closures, set differences, roll-ups): both arms make about 45 single-entity calls, so the transport does not matter. These tasks
are the class the tools handle worst.

### Pilot (medium and the other 44 hard tasks), Haiku, 3 repeats, 360 runs

| | `cli` | `mcp` | difference |
| --- | ---: | ---: | --- |
| hard accuracy (44 tasks) | 40.3 right | 38.7 right | worse by more than one task |
| medium accuracy (16 tasks) | 16.0 | 15.7 | not worse |
| cost per run | $0.0047 | $0.0051 | +8.5%, CI [-0.000, 0.001] |
| turns per run | 21.2 | 20.3 | -4.3%, CI [-4.0, 2.0] |
| tool errors per run | 1.17 | 0.52 | |
| runs answered in 2 or fewer `haya` calls | 27.8% | 28.3% | none |

Per task: `mcp` cheaper in turns on H12 (26 against 90), H11 and H20 (-28 each); dearer on H19 (70 against 37), H01 and M02.
Accuracy: `mcp` worse on H04, H06, H07, H13, H19, HC04, HC13, MC08 (mostly one wrong run in three; H13 is 1 of 3 right), better on
H02, HC15, HC17.

### Smoke (S23, blast radius)

One `impact` call and 2 turns on `mcp`, against 6 calls and 7 turns on `cli`, at $0.0011 against $0.0028. This is the case the
design targets. One task, one run: an anecdote, not a result.

## What the transcripts showed

1. **`find` has no way to list everything.** 54 of 210 `mcp` runs (26%) opened with `find terms:"*"` to list all apps; all 91 such
   calls returned "No matches." The agents then fell back to per-kind filters or walked apps one by one. The CLI has `app ls`. This is
   a design gap in the tool, not agent error: the description says "Words to search for", and `*` is what an agent tries first.
2. **Agents drop the `app:` prefix of an id.** All 29 tool errors in the stage A re-run and 90 of 93 in the pilot were a bare id
   such as `ordering_orders_db` (the tool prints `app:ordering_orders_db`) answered with "No app ...". About 0.5 errors per run.
3. **Ambiguity bugs in `resolveAny`, found and fixed on the way** (commits `0ed593f`, `9411395`): an app and a type with the same
   name were ambiguous, and so was `System/App`, the form the tool prints, because the type's qualified name starts with it. The
   second one cost about 30 calls in one H28 run (119 turns). Both fixes have tests. The H23-H32 comparison above uses the fixed
   server; the first stage A run (cost +12.6%, turns +16.7%) did not.
4. **Enumeration questions go wrong by omission.** In H06, H07 and H13 the wrong `mcp` answers end with the agent saying its
   searches may have missed apps. The tool states completeness for relations, not for a listing built from several filtered `find`
   calls. This is a candidate cause for the accuracy gap, not a confirmed one.
5. **One unexplained "Connection closed"** on a `find` call in one of the first 30 `mcp` runs. It did not repeat in 210 later `mcp`
   runs (180 start lines in the stderr log, no stderr output), and replaying the call works.
6. **Collaborator nodes mislead both arms.** `TaxEngine` and `LegacyErp` appear as nodes in both tools; three of four `cli` misses
   on H23-H32 were that extra item, as in the tier baseline. Not changed, to avoid tuning to the eval.

## Limits of this result

- First pass: Haiku only. The follow-up adds Sonnet (30 tasks, 1 repeat); Opus was not run.
- Small samples: 10 and 60 tasks, 3 repeats, and the CIs include zero for cost and turns.
- The H23-H32 `cli` runs and the `mcp` re-run are a day apart but use the same task text; the pilot's two arms ran in one session.
- The hard tasks were written to be hard for `cli` before the server existed. That keeps them honest, but it favours questions
  that need whole-graph walks, which neither tool does in one call.
- The `mcp` arm has no Bash tool (see the confound above).
- Some of the `cli` error counts are unclassified: the classifier knows the `mcp` wording, so `cli` errors show as "other".

## Recommendations

1. **Claim what the follow-up supports:** `haya mcp` gives the same or better accuracy, removes the need for a Bash tool, and
   needs about 12-31% fewer turns (long whole-graph walks drop from 50-68 turns to 10-14). Cost per run is 10-17% lower on Haiku
   and level on Sonnet. Do not claim a cost saving across models yet.
2. **Done:** a list-everything path in `find` (terms optional when `entity` or a filter is set, `*` as match-all) and ids accepted
   with or without the kind prefix (commits `512fe47`, `d767b23`). Every `find` listing now also ends with `N shown of M` (ADR026).
3. **Done:** H23-H32 and a 40-task pilot slice re-run on both arms (Haiku), then a 30-task Sonnet subset (1 repeat). Next, if wanted:
   more Sonnet repeats or the full 60-task pilot to remove the selection bias, and Opus, which needs a separate approval.
4. **A bulk query** (dependencies of every app in one answer) would address the whole-graph class that dominates the hard tier.
   That is a product decision, not a fix, and should be taken with the owner.
5. **Harness:** keep the cache outside the work dir, the server stderr log and the error classifier; extend the classifier to the
   CLI's wording.

## Reproducing

```bash
dotnet build src/Haya.Tool
bun evals/run.ts --validate && bun evals/run.ts --selftest
bun evals/run.ts --tasks H23,H24,H25,H26,H27,H28,H29,H30,H31,H32 --arms bare,baseline,cli --repeats 3 --model claude-haiku-5-5 --out evals/results/calibrate-h23-32
bun evals/run.ts --tasks H23,H24,H25,H26,H27,H28,H29,H30,H31,H32 --arms mcp --repeats 3 --model claude-haiku-5-5 --out evals/results/mcp-h23-32b
bun evals/run.ts --tasks <60 medium and hard task ids without H23-H32> --arms mcp,cli --repeats 3 --model claude-haiku-5-5 --out evals/results/pilot-b
bun evals/compare.ts evals/results/calibrate-h23-32 evals/results/mcp-h23-32b
bun evals/compare.ts evals/results/pilot-b evals/results/pilot-b --a cli --b mcp
```

## Follow-up, 2026-12-04: re-run after the tool fixes, and Sonnet

Run after the list-all `find`, the bare-id and the ambiguity fixes (commits `512fe47`, `d767b23`). Same harness, strict scoring,
`compare.ts`. Raw runs are in the git-ignored `evals/results/` (`rerun-h23-32`, `pilot-c1`, `pilot-c2`, `sonnet-1`, `sonnet-2`).

| Run | Model | Tasks x repeats | Right, `cli` / `mcp` | Cost per run, `mcp` vs `cli` | Turns per run, `mcp` vs `cli` | Verdict |
| --- | --- | --- | ---: | --- | --- | --- |
| H23-H32 | Haiku 5.5 | 10 x 3 | 8.7 / 8.7 of 10 | -10.4% | -12.5% | NO-GO (bar 20%) |
| Pilot slice | Haiku 5.5 | 40 x 3 | 36.0 / 37.7 of 40 | -16.8%, CI [-0.002, -0.000] | -23.9%, CI [-11.5, -2.3] | GO |
| Sonnet subset | Sonnet 5.5 | 30 x 1 | 29 / 30 | -3.1%, CI [-0.014, 0.008] | -31.0%, CI [-17.3, -3.7] | GO on turns |

- Tool errors per run fell from about 0.5 to 0.0-0.1 on `mcp`; the earlier Haiku result (no clear benefit) is superseded by these.
- On Sonnet the saving is turns, not cost: cost per run is level (the CI includes zero) because `mcp` runs cost more on some tasks
  (H10, H09, H19, H15, H28). Wins are the long walks: H11, H12, H20, H25 and H30 go from 52-68 turns to 10-14.
- Caveats: Sonnet is 1 repeat on 30 tasks chosen from the Haiku movers and H23-H32 (selection bias, no medium tasks to speak of).
  The pilot slice is 40 of 60 tasks, 16 of them picked as earlier movers. The first H23-H32 re-run lost 19 of 60 runs to killed
  `claude` processes (no result message, probably the machine sleeping); those 19 cells were re-run and merged, and later runs
  used `caffeinate`. The `mcp` arm still has no Bash tool, which gives it a head start of about 1.5K tokens per turn.
- Spend: $5.2 before, $0.62 for the H23-H32 re-run, $1.27 for the pilot slice, $4.54 for Sonnet; about $11.7 of the $15 cap.
  No Opus run.
