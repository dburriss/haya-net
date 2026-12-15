# Evals for haya-annotate

Seven annotate scenarios (s1-s7) check the skill annotates a stripped codebase well; four explore scenarios (x1-x4) keep the
annotations and check the agent answers architecture questions (impact through events, unused apps, external blast radius,
what the attributes mean) into `out/answer.md`, scored by `grade_explore.py`. `run_eval.py` runs one scenario end to end with
`claude -p` (arms: no skill, or `--skill-dir` for an old/new skill) and appends cost and score to a ledger. `evals.json` has the prompts and what a
good result looks like; `grade.py` scores a finished run; `build_scenario.py` makes the throwaway copy.
Nothing here touches the real repo: each run works in a copy under a work directory you choose.

```sh
dotnet build src/Haya.Tool -c Release -o /tmp/haya-bin       # build once; avoids lock-file clashes
export HAYA_TOOL_DLL=/tmp/haya-bin/Haya.Tool.dll             # s4 uses src/Haya.Bun/dist/haya (bun run build)

python3 skills/haya-annotate/evals/build_scenario.py s1 skill /tmp/haya-evals   # prints the scenario dir
# give an agent the skill, the scenario dir (work only inside it), bin/haya, and the prompt from evals.json
python3 skills/haya-annotate/evals/grade.py s1 /tmp/haya-evals/s1-skill          # after the agent finishes
```

For a baseline, build `s1 base` and run the same prompt with no skill. The scenarios come from `examples/` with the
attributes stripped (`[System]` too, so the skill has to add it; s1 adds a broker, s3 adds a README that names owners); s5 is in `fixtures/s5`; s6 (`fixtures/s6`) checks *placement*: Startup/Program hold only `App`, collaborators sit on
clients/handlers/stores, `Responsibility` on the orchestrating use case rather than the thin controller or handler
(`references/placement-csharp.md`). s7 (`fixtures/s7`) is the harder version: four layers, so every attribute has
several plausible classes (thin and fat controllers, a thin handler, a use case, a pass-through facade, two wiring classes,
clients and stores). `grade.py` scores placement as optimal, acceptable or wrong; checked against hand-annotated copies it gives
~31/33 for the optimal placement, ~24 for plausible-but-suboptimal (logic on controllers, collaborators on controllers) and ~17 for everything
on `Startup` (the 2 misses of the best case are the CRC/html deliverables). Scores depend
on the tool, so a change to `describe` or `impact` can move them: rerun after tool changes as well as skill edits.

Grader caveats: it checks structure, not wording, and a few checks are strict (for instance s3 skips the User check because its README names none, and s5 expects the
Kafka topic as a collaborator or Queue app, which the task does not demand). Read failures before acting on them.

Explore results (Haiku, N=3, Dec 2026): no skill, old skill and new skill all score 95-100% on x1-x4, so these tasks are near
ceiling and cannot show a gain; the new skill used about 20% less cost and 1-3 fewer turns than the old one.
