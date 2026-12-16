#!/usr/bin/env python3
"""Run one eval end to end with `claude -p`: python3 run_eval.py <scenario> <arm> <rep> <workdir> [--skill-dir DIR] [--model M] [--ledger FILE] [--cap USD]

arm is a label (e.g. old, new, none). With --skill-dir, that folder (SKILL.md + references/) is installed as the project
skill `haya-annotate` in the scenario; without it the agent has no skill. Builds the scenario, runs the agent in it,
grades it (grade.py for s*, grade_explore.py for x*), and appends cost and score to the ledger (default <workdir>/ledger.jsonl).
It refuses to start when the ledger already holds --cap USD (default 6). Needs HAYA_TOOL_DLL (see README).
"""
import argparse, json, os, shutil, subprocess, sys, time
from pathlib import Path

HERE = Path(__file__).resolve().parent
ap = argparse.ArgumentParser()
ap.add_argument("scenario"); ap.add_argument("arm"); ap.add_argument("rep"); ap.add_argument("workdir")
ap.add_argument("--skill-dir"); ap.add_argument("--model", default="haiku")
ap.add_argument("--ledger"); ap.add_argument("--cap", type=float, default=6.0)
ap.add_argument("--run-budget", type=float, default=0.8)
a = ap.parse_args()
work = Path(a.workdir).resolve(); work.mkdir(parents=True, exist_ok=True)
ledger = Path(a.ledger) if a.ledger else work / "ledger.jsonl"
spent = sum(json.loads(l)["cost"] for l in ledger.read_text().splitlines()) if ledger.exists() else 0.0
if spent >= a.cap:
    sys.exit(f"cap reached: spent {spent:.2f} of {a.cap:.2f}")

evals = json.load(open(HERE / "evals.json"))["evals"]
ev = next(e for e in evals if e["scenario"] == a.scenario)
name = f"{a.arm}{a.rep}"
S = Path(subprocess.run([sys.executable, HERE / "build_scenario.py", a.scenario, name, work], check=True,
                        capture_output=True, text=True).stdout.strip().splitlines()[-1])
D = {"s1": "examples/dotnet", "s2": "examples/monorepo/dotnet", "s3": "examples/dotnet", "s4": "examples/typescript/example",
     "s5": "examples/inventory", "s6": "examples/orders", "s7": "examples/shipping", "x1": "examples/dotnet", "x2": "examples/monorepo/dotnet", "x3": "examples/dotnet", "x4": "examples/dotnet"}[a.scenario]
if a.skill_dir:
    dst = S / ".claude/skills/haya-annotate"; dst.mkdir(parents=True)
    shutil.copy(Path(a.skill_dir) / "SKILL.md", dst / "SKILL.md")
    shutil.copytree(Path(a.skill_dir) / "references", dst / "references")
prompt = (f"{ev['prompt']}\n\nWork only inside {S / D}. The `haya` command is on your PATH. "
          f"Write any generated files (CRC, diagrams, answers) to {S / 'out'}/.")
env = dict(os.environ, PATH=f"{S / 'bin'}:{os.environ['PATH']}")
t0 = time.time()
r = subprocess.run(["claude", "-p", prompt, "--model", a.model, "--output-format", "stream-json", "--verbose", "--setting-sources", "project",
                    "--strict-mcp-config", "--permission-mode", "acceptEdits", "--max-budget-usd", str(a.run_budget),
                    "--allowedTools", "Bash,Read,Write,Edit,Glob,Grep,Skill", "--no-session-persistence"],
                   cwd=S, env=env, capture_output=True, text=True, timeout=1500)
events = []
for l in r.stdout.splitlines():
    try:
        events.append(json.loads(l))
    except Exception:
        pass
out = next((e for e in reversed(events) if e.get("type") == "result"), None) or {"result": r.stdout[-500:], "total_cost_usd": 0, "num_turns": 0}
# the skill counts as used when the agent called the Skill tool for it or read its SKILL.md
skill_used = any(b.get("type") == "tool_use" and (b.get("name") == "Skill" or "haya-annotate" in json.dumps(b.get("input", {})))
                 for e in events if e.get("type") == "assistant" for b in e.get("message", {}).get("content", []) if isinstance(b, dict))
(S / "agent.json").write_text(json.dumps(out, indent=1))
grader = "grade_explore.py" if a.scenario.startswith("x") else "grade.py"
g = subprocess.run([sys.executable, HERE / grader, a.scenario, S], capture_output=True, text=True)
gr = json.load(open(S / "grading.json")) if (S / "grading.json").exists() else {"passed": 0, "total": 0}
row = {"scenario": a.scenario, "arm": a.arm, "rep": a.rep, "cost": out.get("total_cost_usd", 0), "turns": out.get("num_turns"),
       "secs": round(time.time() - t0), "passed": gr["passed"], "total": gr["total"], "dir": str(S),
       "skill_used": skill_used}
with open(ledger, "a") as f:
    f.write(json.dumps(row) + "\n")
print(json.dumps(row)); print(g.stdout)
