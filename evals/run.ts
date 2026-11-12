#!/usr/bin/env bun
// Eval runner: does a coding agent answer code and architecture questions better or cheaper with `haya query`?
// See evals/README.md. No dependencies beyond Bun and the `claude` CLI.
import { stripHayaDir } from "./strip-haya.ts";
import { blast, loadOrg } from "./blast-check.ts";
import {
  cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync, chmodSync,
} from "node:fs";
import { tmpdir } from "node:os";
import { basename, dirname, join, relative, resolve } from "node:path";

// ------------------------------------------------------------------ args
const ROOT = resolve(dirname(import.meta.path), "..");
const EVALS = join(ROOT, "evals");

function parseArgs(argv: string[]) {
  const o: Record<string, string | boolean> = {};
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (!a.startsWith("--")) throw new Error(`Unexpected argument ${a}`);
    const k = a.slice(2);
    const next = argv[i + 1];
    if (next === undefined || next.startsWith("--")) o[k] = true;
    else { o[k] = next; i++; }
  }
  return o;
}
const args = parseArgs(process.argv.slice(2));
if (args.help) {
  console.log(`bun evals/run.ts [flags]
  --tasks <ids|all>        comma separated task ids (default all)
  --arms <list>            bare,baseline,cli,cli-hybrid,static,codegraph (default baseline,cli,static)
  --repeats <n>            runs per task and arm (default 3)
  --model <id>             default claude-sonnet-5-5
  --out <dir>              default evals/results/<timestamp>/
  --max-budget <usd>       passed to claude --max-budget-usd, per run (default 1)
  --timeout <seconds>      per run (default 600)
  --tool <path>            Haya.Tool.dll (default src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll)
  --keep                   keep the temp work dirs
  --dry-run                print the commands, run nothing
  --validate               check every expected string against the sample data and describe files, then exit
  --selftest               unit-check the exact scorer on hand-written answers, then exit
  --rescore <results dir>  recompute correct/jaccard of the blast tasks in <dir>/results.jsonl with the current scorer and
                           rewrite summary.md (in place, or into --out). Answers without an ANSWER: line use a heuristic
                           and get rescored_heuristic: true`);
  process.exit(0);
}
const ARMS = String(args.arms ?? "baseline,cli,static").split(",").map((s) => s.trim()).filter(Boolean);
for (const a of ARMS) if (!["bare", "baseline", "cli", "cli-hybrid", "static", "codegraph"].includes(a)) throw new Error(`Unknown arm ${a}`);
const REPEATS = Number(args.repeats ?? 3);
const MODEL = String(args.model ?? "claude-sonnet-5-5");
const MAX_BUDGET = args["max-budget"] === undefined ? "1" : String(args["max-budget"]);
const TIMEOUT_S = Number(args.timeout ?? 600);
const DRY = args["dry-run"] === true;
const KEEP = args.keep === true;
const TOOL_DLL = resolve(String(args.tool ?? join(ROOT, "src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll")));
const stamp = new Date().toISOString().replace(/[:.]/g, "-").replace("Z", "");
const OUT = resolve(String(args.out ?? join(EVALS, "results", stamp)));

// ------------------------------------------------------------------ tasks
type Task = {
  id: string; kind: "localization" | "system"; target: string; prompt: string;
  expected?: string[]; check: "all" | "any" | "exact"; fact?: string; subtype?: string; tags?: string[];
  // check: exact (blast radius): the whole set of affected apps and teams, and how many of each
  root?: string; expected_set?: string[]; expected_teams?: string[]; expected_counts?: { apps: number; teams: number };
};
const tasksFile = readFileSync(join(EVALS, "tasks.yaml"), "utf8");
const ALL_TASKS: Task[] = (Bun as any).YAML.parse(tasksFile);

const norm = (s: string) => s.toLowerCase().replaceAll("\\", "/");

// Every app name of the sample org, from the describe files (`meta.appName`): what `exact` checks the answer against.
function allAppNames(): string[] {
  const dir = join(ROOT, "examples/org-explorer/describe");
  const names = new Set<string>();
  for (const f of readdirSync(dir)) {
    const text = readFileSync(join(dir, f), "utf8");
    const doc = f.endsWith(".json") ? JSON.parse(text) : (Bun as any).YAML.parse(text);
    for (const a of doc.apps ?? []) if (a.meta?.appName) names.add(a.meta.appName);
  }
  return [...names].sort();
}
let appNames: string[] | undefined;
const APPS = () => (appNames ??= allAppNames());

type Score = { correct: boolean; jaccard: number | null; heuristic?: boolean };

// The strict final line of a blast answer: `ANSWER: apps=A, B | teams=T, U | counts=2,2` (the last line starting with ANSWER:).
type Parsed = { apps: string[]; teams: string[]; counts: [number, number] };
const splitList = (s: string) => s.split(",").map((x) => x.trim().toLowerCase()).filter(Boolean);
// "Billing team" and "Billing" name the same team: owners only say "team" in the annotations, which the bare arm lacks.
const teamKey = (s: string) => s.trim().toLowerCase().replace(/\s+team$/, "");
function parseAnswerLine(answer: string): Parsed | null {
  const lines = answer.split("\n").map((l) => l.trim().replace(/^[\s*_`>]+|[\s*_`]+$/g, "")).filter((l) => /^ANSWER:/i.test(l));
  const line = lines[lines.length - 1];
  if (!line) return null;
  const m = /^ANSWER:\s*apps=(.*?)\s*\|\s*teams=(.*?)\s*\|\s*counts=\s*(\d+)\s*,\s*(\d+)\s*$/i.exec(line);
  if (!m) return null;
  return { apps: splitList(m[1]), teams: splitList(m[2]).map(teamKey), counts: [Number(m[3]), Number(m[4])] };
}

const jaccardOf = (exp: Set<string>, got: Set<string>) => {
  const inter = [...exp].filter((e) => got.has(e)).length;
  const union = new Set([...exp, ...got]).size;
  return union === 0 ? 1 : inter / union;
};
const sameSet = (a: Set<string>, b: Set<string>) => a.size === b.size && [...a].every((x) => b.has(x));

// Exact set equality on apps and on teams, counts equal to the expected counts and to the listed set sizes. The root app in
// the list is an extra. Prose is ignored: only the ANSWER: line counts. Missing or malformed line: incorrect, jaccard 0.
function scoreExact(task: Task, answer: string): Score {
  const p = parseAnswerLine(answer);
  if (!p) return { correct: false, jaccard: 0 };
  const expected = task.expected_set ?? [];
  const exp = new Set(expected.map((e) => e.trim().toLowerCase()));
  const got = new Set(p.apps);
  const expTeams = new Set((task.expected_teams ?? []).map(teamKey));
  const c = task.expected_counts ?? { apps: expected.length, teams: expTeams.size };
  const countsOk = p.counts[0] === c.apps && p.counts[1] === c.teams && p.counts[0] === got.size && p.counts[1] === new Set(p.teams).size;
  return { correct: sameSet(exp, got) && sameSet(expTeams, new Set(p.teams)) && countsOk, jaccard: jaccardOf(exp, got) };
}

// ---- rescoring of answers from before the ANSWER: line existed (heuristic, `rescored_heuristic: true`)
const escapeRe = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
// An app name on word boundaries, case-insensitive: `OrderServiceClient` is not `OrderService`.
const mentionsApp = (text: string, name: string) => new RegExp(`(?<![A-Za-z0-9_])${escapeRe(name)}(?![A-Za-z0-9_])`, "i").test(text);
// "8 apps", "8 unique applications", "applications: 8", "apps affected = 8", with markdown emphasis ignored.
function statesCount(answer: string, n: number, noun: string): boolean {
  const a = answer.replace(/[*_`]/g, "");
  const words = `(?:(?:unique|distinct|affected|different|total|downstream|dependent)\\s+)*`;
  const after = new RegExp(`(?<![\\d.])${n}\\s+${words}${noun}\\b`, "i");
  const before = new RegExp(`\\b${noun}\\b[^\\n\\d]{0,40}?[:=\\u2192-]+\\s*${n}(?![\\d.])`, "i");
  return after.test(a) || before.test(a);
}
// App names of the bullet or numbered items under the first "affected" heading or list line, before any "teams" heading.
// Per item the part before a dash or colon (the name, not the explanation) when it names an app.
function heuristicApps(answer: string): Set<string> {
  const isItem = (l: string) => /^\s*(?:[-*\u2022]|\d+[.)])\s+/.test(l);
  const lines = answer.split("\n");
  const isTeams = (l: string) => !isItem(l) && /^\s*(?:#+\s*|\*\*|\|)?\s*(?:affected |owning |impacted |the )?teams?\b[^.]{0,40}$/i.test(l);
  let start = lines.findIndex((l) => !isItem(l) && /affected/i.test(l));
  if (start < 0) start = lines.findIndex(isItem) - 1;
  const found = new Set<string>();
  const names = (text: string) => APPS().filter((n) => mentionsApp(text, n));
  let items = 0;
  for (let i = start + 1; i < lines.length; i++) {
    const l = lines[i];
    if (isTeams(l)) break;
    if (!isItem(l)) continue;
    items++;
    const body = l.replace(/^\s*(?:[-*\u2022]|\d+[.)])\s+/, "").replace(/[*_`]/g, "");
    const lead = body.split(/\s[\u2014\u2013-]\s|\s*\(|:\s/)[0];
    const inLead = names(lead);
    for (const n of inLead.length ? inLead : names(body).slice(0, 1)) found.add(n.toLowerCase());
  }
  if (items === 0) { // no list: every app named before the teams heading
    const end = lines.findIndex((l) => /^\s*(?:#+\s*|\*\*)?teams?\b/i.test(l));
    for (const n of names(lines.slice(0, end < 0 ? lines.length : end).join("\n"))) found.add(n.toLowerCase());
  }
  return found;
}
function scoreExactHeuristic(task: Task, answer: string): Score {
  const exp = new Set((task.expected_set ?? []).map((e) => e.toLowerCase()));
  const root = (task.root ?? "").toLowerCase();
  const got = heuristicApps(answer);
  got.delete(root); // old answers mention the root in prose; the heuristic does not hold that against them
  const c = task.expected_counts ?? { apps: exp.size, teams: (task.expected_teams ?? []).length };
  const countsOk = statesCount(answer, c.apps, "(?:applications?|apps?)") && statesCount(answer, c.teams, "teams?");
  return { correct: sameSet(exp, got) && countsOk, jaccard: jaccardOf(exp, got), heuristic: true };
}

function score(task: Task, answer: string): Score {
  if (task.check === "exact") return scoreExact(task, answer);
  const a = norm(answer);
  const hit = (e: string) => a.includes(norm(e));
  const exp = task.expected ?? [];
  return { correct: task.check === "all" ? exp.every(hit) : exp.some(hit), jaccard: null };
}

const wanted = String(args.tasks ?? "all");
const TASKS = wanted === "all"
  ? ALL_TASKS
  : wanted.split(",").map((id) => {
      const t = ALL_TASKS.find((x) => x.id === id.trim());
      if (!t) throw new Error(`Unknown task ${id}`);
      return t;
    });

// ------------------------------------------------------------------ shell helpers
const q = (s: string) => (/^[A-Za-z0-9_@%+=:,./-]+$/.test(s) ? s : `'${s.replaceAll("'", `'\\''`)}'`);
const show = (argv: string[]) => argv.map(q).join(" ");

function sh(argv: string[], cwd: string) {
  const r = Bun.spawnSync(argv, { cwd, stdout: "pipe", stderr: "pipe" });
  if (r.exitCode !== 0) throw new Error(`${show(argv)} failed (${r.exitCode}):\n${r.stdout}\n${r.stderr}`);
  return r.stdout.toString();
}

// ------------------------------------------------------------------ sample data, caches, work dirs
const SAMPLE = join(ROOT, "evals/sample-data");
const CACHE = join(OUT, "_cache");
const BIN = join(CACHE, "bin");
const INDEX_DIR = join(CACHE, "index");
const INDEX_HYBRID_DIR = join(CACHE, "index-hybrid"); // `haya index --search hybrid`, for the cli-hybrid arm
const BIN_HYBRID = join(CACHE, "bin-hybrid"); // its haya wrapper (FERRET_OFFLINE=1)
const ARCH_DIR = join(CACHE, "architecture");
// codegraph (tree-sitter graph in SQLite), installed via mise, not on PATH. Telemetry is always off.
const CODEGRAPH_BIN = resolve(String(args["codegraph-bin"] ?? process.env.CODEGRAPH_BIN ??
  join(process.env.HOME ?? "", ".local/share/mise/installs/github-colbymchenry-codegraph/1.6.2/bin/codegraph")));
const CG_SRC = join(CACHE, "codegraph-src"); // filtered copy the index is built from
const CG_INDEX = join(CACHE, "codegraph-index"); // the resulting .codegraph/ folder
const EXCLUDE = new Set(["bin", "obj", "FACTS.md", "CONVENTIONS.md", "README.md", "check.ts", "Directory.Build.props", ".DS_Store"]);

function appSolutions(): string[] {
  const out: string[] = [];
  for (const sys of readdirSync(SAMPLE).sort()) {
    const sd = join(SAMPLE, sys);
    if (!statSync(sd).isDirectory() || sys === "Stubs") continue;
    for (const app of readdirSync(sd).sort()) {
      const sln = join(sd, app, `${app}.sln`);
      if (existsSync(sln)) out.push(relative(SAMPLE, sln));
    }
  }
  return out;
}
function systemDirs(): string[] {
  return readdirSync(SAMPLE).sort().filter((d) => statSync(join(SAMPLE, d)).isDirectory() && d !== "Stubs");
}

function ensureWrapper() {
  mkdirSync(BIN, { recursive: true });
  const p = join(BIN, "haya");
  writeFileSync(p, `#!/bin/sh\nexec dotnet ${q(TOOL_DLL)} "$@"\n`);
  chmodSync(p, 0o755);
}
// The semantic model is downloaded once while the hybrid index is built (default per-user cache, outside the repo); runs
// are offline so they can never hit the network.
function ensureHybridWrapper() {
  mkdirSync(BIN_HYBRID, { recursive: true });
  const p = join(BIN_HYBRID, "haya");
  writeFileSync(p, `#!/bin/sh\nexport FERRET_OFFLINE=1\nexec dotnet ${q(TOOL_DLL)} "$@"\n`);
  chmodSync(p, 0o755);
}

// Built once per session, outside any timed run. Runs in the original sample-data (needs obj/ and the Haya project
// reference). The absolute prefix is then stripped from index.json so the agent never sees the repo path.
function ensureIndex(hybrid = false) {
  const dir = hybrid ? INDEX_HYBRID_DIR : INDEX_DIR;
  if (existsSync(join(dir, "index.json"))) return;
  console.log(`Building the haya index${hybrid ? " (hybrid; downloads the ~32 MB model on first use)" : ""} (once, about 30-60 s)...`);
  mkdirSync(dir, { recursive: true });
  sh(["dotnet", TOOL_DLL, "index", ...(hybrid ? ["--search", "hybrid"] : []), "--index", dir, ...appSolutions()], SAMPLE);
  const f = join(dir, "index.json");
  writeFileSync(f, readFileSync(f, "utf8").replaceAll(SAMPLE + "/", ""));
}

// codegraph stores only relative paths, so the .codegraph/ folder built from the filtered copy works in any work dir
// (verified by copying it elsewhere). Built from a copy that excludes FACTS.md etc., never in sample-data itself.
function ensureCodegraph() {
  if (existsSync(join(CG_INDEX, "codegraph.db"))) return;
  if (!existsSync(CODEGRAPH_BIN)) throw new Error(`codegraph not found at ${CODEGRAPH_BIN} (set --codegraph-bin or CODEGRAPH_BIN)`);
  console.log("Building the codegraph index (once, a few seconds)...");
  rmSync(CG_SRC, { recursive: true, force: true });
  cpSync(SAMPLE, CG_SRC, { recursive: true, filter: (src) => !EXCLUDE.has(basename(src)) });
  const env = { ...(process.env as Record<string, string>), CODEGRAPH_TELEMETRY: "0", DO_NOT_TRACK: "1" };
  const r = Bun.spawnSync([CODEGRAPH_BIN, "init", CG_SRC], { env, stdout: "pipe", stderr: "pipe" });
  if (r.exitCode !== 0) throw new Error(`codegraph init failed: ${r.stderr.toString()}`);
  cpSync(join(CG_SRC, ".codegraph"), CG_INDEX, { recursive: true });
  rmSync(CG_SRC, { recursive: true, force: true });
}
function ensureCodegraphWrapper() {
  mkdirSync(BIN, { recursive: true });
  const p = join(BIN, "codegraph");
  writeFileSync(p, `#!/bin/sh\nexport CODEGRAPH_TELEMETRY=0 DO_NOT_TRACK=1\nexec ${q(CODEGRAPH_BIN)} "$@"\n`);
  chmodSync(p, 0o755);
}

// One describe file per system at `members`, as org-explorer does.
function ensureArchitecture() {
  if (existsSync(ARCH_DIR) && readdirSync(ARCH_DIR).length > 0) return;
  console.log("Generating architecture/ (once)...");
  mkdirSync(ARCH_DIR, { recursive: true });
  for (const sys of systemDirs()) {
    const slns = readdirSync(join(SAMPLE, sys)).sort()
      .map((app) => join(sys, app, `${app}.sln`)).filter((p) => existsSync(join(SAMPLE, p)));
    sh(["dotnet", TOOL_DLL, "describe", "-d", "members", "-f", "yaml", "-o", join(ARCH_DIR, `${sys.toLowerCase()}.yaml`), ...slns], SAMPLE);
  }
  for (const f of readdirSync(ARCH_DIR)) {
    const p = join(ARCH_DIR, f);
    writeFileSync(p, readFileSync(p, "utf8").replaceAll(SAMPLE + "/", ""));
  }
}

function prepareWorkDir(arm: string): string {
  const dir = mkdtempSync(join(tmpdir(), `haya-eval-${arm}-`));
  cpSync(SAMPLE, dir, { recursive: true, filter: (src) => !EXCLUDE.has(basename(src)) });
  if (arm === "bare") stripHayaDir(dir); // no Haya annotations anywhere in the code
  cpSync(join(EVALS, "arms", arm, "CLAUDE.md"), join(dir, "CLAUDE.md"));
  if (arm === "cli") cpSync(INDEX_DIR, join(dir, ".haya", "index"), { recursive: true });
  if (arm === "cli-hybrid") cpSync(INDEX_HYBRID_DIR, join(dir, ".haya", "index"), { recursive: true });
  if (arm === "codegraph") cpSync(CG_INDEX, join(dir, ".codegraph"), { recursive: true });
  if (arm === "static") cpSync(ARCH_DIR, join(dir, "architecture"), { recursive: true });
  return dir;
}

// ------------------------------------------------------------------ claude command
const READ_ONLY_SHELL = [
  "cat", "head", "tail", "less", "more", "sed", "awk", "grep", "egrep", "rg", "ag", "find", "fd", "ls", "tree", "wc",
  "sort", "uniq", "cut", "tr", "diff", "file", "stat", "xargs", "strings", "nl", "od", "xxd", "jq", "git",
];
function claudeArgv(task: Task, arm: string): string[] {
  const tools = ["Read", "Grep", "Glob"];
  const allowed = ["Read", "Grep", "Glob"];
  if (arm === "cli" || arm === "cli-hybrid") { tools.push("Bash"); allowed.push("Bash(haya *)"); }
  if (arm === "codegraph") { tools.push("Bash"); allowed.push("Bash(codegraph *)"); }
  // dontAsk still auto-approves read-only shell commands (cat, sed, ls, ...), which would give the Bash arms extra file
  // access. Deny them in every arm so the only file access is Read/Grep/Glob plus the arm's own CLI.
  const denied = READ_ONLY_SHELL.flatMap((c) => [`Bash(${c})`, `Bash(${c} *)`]);
  const argv = [
    "claude", "-p", task.prompt,
    "--output-format", "stream-json", "--verbose",
    "--model", MODEL,
    "--tools", tools.join(","),
    "--allowedTools", allowed.join(","),
    "--disallowedTools", denied.join(","),
    "--permission-mode", "dontAsk",
    "--setting-sources", "project",
    "--strict-mcp-config",
    "--disable-slash-commands",
    "--no-session-persistence",
  ];
  if (MAX_BUDGET !== "0") argv.push("--max-budget-usd", MAX_BUDGET);
  return argv;
}
function claudeEnv(arm: string): Record<string, string> {
  const env: Record<string, string> = { ...(process.env as Record<string, string>), CLAUDE_CODE_DISABLE_AUTO_MEMORY: "1" };
  if (arm === "cli" || arm === "codegraph") env.PATH = `${BIN}:${env.PATH}`;
  if (arm === "cli-hybrid") env.PATH = `${BIN_HYBRID}:${env.PATH}`;
  return env;
}

// ------------------------------------------------------------------ one run
type Row = {
  task: string; kind: string; arm: string; repeat: number; model: string; correct: boolean; jaccard: number | null; answer: string;
  is_error: boolean; cost_usd: number | null; turns: number | null; duration_ms: number | null;
  input_tokens: number; output_tokens: number; cache_creation_tokens: number; cache_read_tokens: number; total_tokens: number;
  tool_calls: number; tool_errors: number; haya_calls: number; codegraph_calls?: number; tools: Record<string, number>; stop_reason?: string; error?: string; rescored_heuristic?: boolean;
};

async function runOne(task: Task, arm: string, repeat: number): Promise<Row> {
  const work = prepareWorkDir(arm);
  const argv = claudeArgv(task, arm);
  const base: Row = {
    task: task.id, kind: task.kind, arm, repeat, model: MODEL, correct: false, jaccard: null, answer: "", is_error: true,
    cost_usd: null, turns: null, duration_ms: null, input_tokens: 0, output_tokens: 0, cache_creation_tokens: 0,
    cache_read_tokens: 0, total_tokens: 0, tool_calls: 0, tool_errors: 0, haya_calls: 0, codegraph_calls: 0, tools: {},
  };
  try {
    const proc = Bun.spawn(argv, { cwd: work, env: claudeEnv(arm), stdout: "pipe", stderr: "pipe", stdin: "ignore" });
    const timer = setTimeout(() => proc.kill(), TIMEOUT_S * 1000);
    const [stdout, stderr] = await Promise.all([new Response(proc.stdout).text(), new Response(proc.stderr).text()]);
    await proc.exited;
    clearTimeout(timer);
    mkdirSync(join(OUT, "raw"), { recursive: true });
    writeFileSync(join(OUT, "raw", `${task.id}-${arm}-${repeat}.jsonl`), stdout);

    const toolNames = new Map<string, string>(); // tool_use id -> name
    for (const line of stdout.split("\n")) {
      if (!line.trim()) continue;
      let m: any;
      try { m = JSON.parse(line); } catch { continue; }
      if (m.type === "assistant") {
        for (const b of m.message?.content ?? []) {
          if (b.type !== "tool_use") continue;
          base.tool_calls++;
          base.tools[b.name] = (base.tools[b.name] ?? 0) + 1;
          toolNames.set(b.id, b.name);
          if (b.name === "Bash" && /(^|[\s;&|(])haya\s/.test(String(b.input?.command ?? ""))) base.haya_calls++;
          if (b.name === "Bash" && /(^|[\s;&|(])codegraph\s/.test(String(b.input?.command ?? ""))) base.codegraph_calls = (base.codegraph_calls ?? 0) + 1;
        }
      } else if (m.type === "user") {
        for (const b of Array.isArray(m.message?.content) ? m.message.content : []) {
          if (b.type === "tool_result" && b.is_error) base.tool_errors++;
        }
      } else if (m.type === "result") {
        const u = m.usage ?? {};
        base.answer = String(m.result ?? "");
        base.is_error = m.is_error === true;
        base.cost_usd = m.total_cost_usd ?? null;
        base.turns = m.num_turns ?? null;
        base.duration_ms = m.duration_ms ?? null;
        base.input_tokens = u.input_tokens ?? 0;
        base.output_tokens = u.output_tokens ?? 0;
        base.cache_creation_tokens = u.cache_creation_input_tokens ?? 0;
        base.cache_read_tokens = u.cache_read_input_tokens ?? 0;
        base.stop_reason = m.subtype;
      }
    }
    base.total_tokens = base.input_tokens + base.output_tokens + base.cache_creation_tokens + base.cache_read_tokens;
    if (!base.answer && !base.error) base.error = (stderr || "no result message").slice(0, 500);
    const sc = score(task, base.answer);
    base.correct = !base.is_error && sc.correct;
    base.jaccard = sc.jaccard;
  } catch (e: any) {
    base.error = String(e?.message ?? e).slice(0, 500);
  } finally {
    if (!KEEP) rmSync(work, { recursive: true, force: true });
    else console.log(`  kept ${work}`);
  }
  return base;
}

// ------------------------------------------------------------------ summary
const mean = (xs: number[]) => (xs.length ? xs.reduce((a, b) => a + b, 0) / xs.length : NaN);
const f = (n: number, d = 2) => (Number.isFinite(n) ? n.toFixed(d) : "-");
const pct = (n: number) => (Number.isFinite(n) ? `${(n * 100).toFixed(0)}%` : "-");

type Ctx = { model: string; repeats: number; arms: string[]; tasks: Task[]; note?: string };
const RUN_CTX = (): Ctx => ({ model: MODEL, repeats: REPEATS, arms: ARMS, tasks: TASKS });

function summarise(rows: Row[], ctx: Ctx = RUN_CTX()): string {
  const { arms: ARMS, tasks: TASKS } = ctx;
  const lines: string[] = [];
  lines.push(`# Eval summary`, "", `Model \`${ctx.model}\`, ${rows.length} runs, ${ctx.repeats} repeat(s). Generated ${new Date().toISOString()}.`, "");
  if (ctx.note) lines.push(ctx.note, "");
  const arms = ARMS.filter((a) => rows.some((r) => r.arm === a));
  const stats = (rs: Row[]) => ({
    n: rs.length,
    acc: mean(rs.map((r) => (r.correct ? 1 : 0))),
    cost: mean(rs.filter((r) => r.cost_usd != null).map((r) => r.cost_usd!)),
    tokens: mean(rs.map((r) => r.total_tokens)),
    out: mean(rs.map((r) => r.output_tokens)),
    turns: mean(rs.filter((r) => r.turns != null).map((r) => r.turns!)),
    tools: mean(rs.map((r) => r.tool_calls)),
    errs: mean(rs.map((r) => r.tool_errors)),
    haya: mean(rs.map((r) => r.haya_calls)),
    cg: mean(rs.map((r) => r.codegraph_calls ?? 0)),
    secs: mean(rs.filter((r) => r.duration_ms != null).map((r) => r.duration_ms! / 1000)),
  });
  lines.push("## Per arm and task kind", "",
    "| arm | kind | runs | accuracy | mean cost (USD) | mean tokens (all) | mean output tokens | mean turns | mean tool calls | mean tool errors | mean haya calls | mean codegraph calls | mean secs |",
    "| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
  const table: Record<string, ReturnType<typeof stats>> = {};
  for (const arm of arms) for (const kind of ["localization", "system", "all"]) {
    const rs = rows.filter((r) => r.arm === arm && (kind === "all" || r.kind === kind));
    if (!rs.length) continue;
    const s = stats(rs);
    table[`${arm}/${kind}`] = s;
    lines.push(`| ${arm} | ${kind} | ${s.n} | ${pct(s.acc)} | ${f(s.cost, 4)} | ${f(s.tokens, 0)} | ${f(s.out, 0)} | ${f(s.turns, 1)} | ${f(s.tools, 1)} | ${f(s.errs, 1)} | ${f(s.haya, 1)} | ${f(s.cg, 1)} | ${f(s.secs, 1)} |`);
  }
  const subtypes = ["ownership", "impact", "routing", "via", "blast", "blast-events"].filter((st) => TASKS.some((t) => t.subtype === st));
  if (subtypes.length) {
    const subOf = new Map(TASKS.map((t) => [t.id, t.subtype]));
    lines.push("", "## Accuracy per system-task subtype", "",
      `| arm | ${subtypes.join(" | ")} |`, `| --- | ${subtypes.map(() => "---:").join(" | ")} |`);
    for (const arm of arms) {
      const cells = subtypes.map((st) => {
        const rs = rows.filter((r) => r.arm === arm && subOf.get(r.task) === st);
        return rs.length ? `${pct(mean(rs.map((r) => (r.correct ? 1 : 0))))} (${rs.filter((r) => r.correct).length}/${rs.length})` : "-";
      });
      lines.push(`| ${arm} | ${cells.join(" | ")} |`);
    }
    lines.push("", "Ownership facts (team, tier, lifecycle) exist only in the annotations, so the `bare` arm is not expected to answer them.");
  }
  lines.push("", "Tokens (all) = input + output + cache creation + cache read. Cost is `total_cost_usd` from the claude result.", "");

  lines.push("## Per task", "", `| task | kind | ${arms.map((a) => `${a} correct`).join(" | ")} |`, `| --- | --- | ${arms.map(() => "---:").join(" | ")} |`);
  for (const t of TASKS) {
    const cells = arms.map((a) => {
      const rs = rows.filter((r) => r.task === t.id && r.arm === a);
      return rs.length ? `${rs.filter((r) => r.correct).length}/${rs.length}` : "-";
    });
    lines.push(`| ${t.id} | ${t.kind} | ${cells.join(" | ")} |`);
  }

  const blast = rows.filter((r) => r.jaccard != null);
  if (blast.length) {
    lines.push("", "## Blast radius (check: exact, the ANSWER: line only)", "", "| arm | runs | exact | mean Jaccard (apps) |", "| --- | ---: | ---: | ---: |");
    for (const arm of arms) {
      const rs = blast.filter((r) => r.arm === arm);
      if (rs.length) lines.push(`| ${arm} | ${rs.length} | ${pct(mean(rs.map((r) => (r.correct ? 1 : 0))))} | ${f(mean(rs.map((r) => r.jaccard!)), 2)} |`);
    }
  }
  lines.push("", "## Go / no-go", "",
    "Rule (from `research/agent-code-context.md`): continue if the Haya arm matches baseline correctness with clearly fewer",
    "tokens or turns, or answers system questions the baseline gets wrong. Here the Haya arm is `cli`; `static` separates",
    "the content from the delivery.", "");
  const b = table["baseline/all"], c = table["cli/all"], bs = table["baseline/system"], cs = table["cli/system"];
  if (b && c) {
    const matches = c.acc >= b.acc - 1e-9;
    const fewerTokens = c.tokens <= 0.8 * b.tokens, fewerTurns = c.turns <= 0.8 * b.turns;
    const sysBetter = bs && cs ? cs.acc > bs.acc + 1e-9 : false;
    lines.push(`- cli vs baseline accuracy: ${pct(c.acc)} vs ${pct(b.acc)} (${matches ? "matches or beats" : "below"})`);
    lines.push(`- mean tokens: ${f(c.tokens, 0)} vs ${f(b.tokens, 0)} (${fewerTokens ? "clearly fewer, at least 20% less" : "not clearly fewer"})`);
    lines.push(`- mean turns: ${f(c.turns, 1)} vs ${f(b.turns, 1)} (${fewerTurns ? "clearly fewer, at least 20% less" : "not clearly fewer"})`);
    if (bs && cs) lines.push(`- system questions: ${pct(cs.acc)} vs ${pct(bs.acc)} (${sysBetter ? "cli answers more" : "no gain"})`);
    const go = (matches && (fewerTokens || fewerTurns)) || sysBetter;
    lines.push("", `**Indicative verdict: ${go ? "GO" : "NO-GO"}.** ${rows.length < 60 ? "Few runs, so treat this as a smoke test, not evidence." : ""}`);
    const st = table["static/all"];
    if (st) lines.push(`- static arm for contrast: accuracy ${pct(st.acc)}, mean tokens ${f(st.tokens, 0)}, mean turns ${f(st.turns, 1)}. If static matches cli, the content helps but the CLI delivery adds nothing.`);
  } else {
    lines.push("The baseline and cli arms were not both run, so no verdict can be given.");
  }
  lines.push("");
  return lines.join("\n");
}

// ------------------------------------------------------------------ validate
function validate(): number {
  const bad: string[] = [];
  const describeText = readdirSync(join(ROOT, "examples/org-explorer/describe"))
    .map((f) => readFileSync(join(ROOT, "examples/org-explorer/describe", f), "utf8")).join("\n");
  const sampleFiles: string[] = [];
  const walk = (d: string) => {
    for (const n of readdirSync(d)) {
      if (EXCLUDE.has(n)) continue;
      const p = join(d, n);
      statSync(p).isDirectory() ? walk(p) : sampleFiles.push(p);
    }
  };
  walk(SAMPLE);
  const csText = sampleFiles.filter((p) => p.endsWith(".cs")).map((p) => [p, readFileSync(p, "utf8")] as const);
  const apps = new Set(APPS());
  const org = loadOrg();
  const owners = new Set(org.owner.values());
  for (const t of ALL_TASKS) {
    if (t.check === "exact") {
      // independent recomputation of the blast radius from the describe files
      const set = t.expected_set ?? [], teams = t.expected_teams ?? [];
      for (const n of [...set, t.root ?? ""]) if (!apps.has(n)) bad.push(`${t.id}: ${n} is not an app`);
      for (const o of teams) if (!owners.has(o)) bad.push(`${t.id}: ${o} is not a team`);
      if (t.expected_counts?.apps !== set.length || t.expected_counts?.teams !== teams.length) bad.push(`${t.id}: expected_counts disagree with the sets`);
      // independent computation (blast-check.ts): the reading is the subtype, the answer must differ for blast-events
      const mode = t.subtype === "blast-events";
      const got = blast(org, t.root!, { throughEvents: mode });
      if (got.apps.join() !== [...set].sort().join()) bad.push(`${t.id}: expected_set ${[...set].sort()} differs from blast-check ${got.apps}`);
      if (got.teams.join() !== [...teams].sort().join()) bad.push(`${t.id}: expected_teams ${[...teams].sort()} differ from blast-check ${got.teams}`);
      if (mode && blast(org, t.root!, { throughEvents: false }).apps.join() === got.apps.join()) bad.push(`${t.id}: blast-events answer equals the dependency reading`);
      if (!t.prompt.includes("ANSWER: apps=<comma-separated app names> | teams=<comma-separated team names> | counts=<apps>,<teams>")) bad.push(`${t.id}: prompt lacks the ANSWER line instruction`);
      continue;
    }
    for (const e of t.expected!) {
      if (t.kind === "localization" && e.includes("/")) {
        const hits = csText.filter(([p]) => norm(p).endsWith("/" + norm(e)));
        if (!hits.length) bad.push(`${t.id}: file ${e} not found`);
      } else if (t.kind === "localization") {
        const re = new RegExp(`\\b(class|record|struct|interface|enum)\\s+${e}\\b`);
        if (!csText.some(([, c]) => re.test(c))) bad.push(`${t.id}: type ${e} not declared`);
      } else if (!new RegExp(`\\b${e}\\b`).test(describeText) && !csText.some(([, c]) => new RegExp(`\\b${e}\\b`).test(c))) {
        bad.push(`${t.id}: ${e} not in describe files or sample code`);
      }
    }
    if (t.kind === "localization" && t.expected!.length === 2 && t.expected![0].includes("/")) {
      const [file, cls] = t.expected!;
      const [, content] = csText.find(([p]) => norm(p).endsWith("/" + norm(file))) ?? [];
      if (content && !new RegExp(`\\b${cls}\\b`).test(content)) bad.push(`${t.id}: ${cls} is not in ${file}`);
    }
  }
  const counts = ALL_TASKS.reduce((m, t) => ((m[t.kind] = (m[t.kind] ?? 0) + 1), m), {} as Record<string, number>);
  console.log(`tasks: ${JSON.stringify(counts)}`);
  console.log(bad.length ? `PROBLEMS:\n${bad.join("\n")}` : "all expected strings found");
  return bad.length ? 1 : 0;
}

// ------------------------------------------------------------------ selftest
function selftest(): number {
  const t = ALL_TASKS.find((x) => x.id === "S17")!;
  const line = "ANSWER: apps=PaymentGateway, RefundService, InvoiceWorker, PaymentsApi, ReturnsApi, CheckoutApi, WebShop, MobileBff | teams=Billing team, Ordering team, Storefront team | counts=8,3";
  const prose = "If LedgerService goes down, 8 applications and 3 teams are affected. LedgerDb is also absent, so I did not count it, and OrderService only reads from the same queue.\n\n";
  const cases: [string, string, boolean][] = [
    ["correct", `${prose}${line}`, true],
    ["correct, markdown around the line and lower case names", `${prose}**${line.toLowerCase().replace("answer", "ANSWER")}**`, true],
    ["extra app in the line", `${prose}${line.replace("MobileBff |", "MobileBff, LedgerDb |").replace("counts=8,3", "counts=9,3")}`, false],
    ["extra app mentioned only in prose", `${prose}OrderService and EventCollector are not affected.\n${line}`, true],
    ["root listed in the line", `${prose}${line.replace("MobileBff |", "MobileBff, LedgerService |").replace("counts=8,3", "counts=9,3")}`, false],
    ["missing app", `${prose}${line.replace(" MobileBff", "").replace("counts=8,3", "counts=7,3")}`, false],
    ["missing line", prose + "Apps: PaymentGateway, RefundService, InvoiceWorker, PaymentsApi, ReturnsApi, CheckoutApi, WebShop, MobileBff.", false],
    ["malformed line", `${prose}ANSWER: 8 apps, 3 teams`, false],
    ["counts disagree with the list", `${prose}${line.replace("counts=8,3", "counts=7,3")}`, false],
    ["counts disagree with the expected", `${prose}${line.replace("PaymentsApi, ", "").replace("counts=8,3", "counts=7,3")}`, false],
    ["wrong team", `${prose}${line.replace("Storefront team", "Shipping team")}`, false],
    ["lookalike name", `${prose}${line.replace("PaymentsApi,", "PaymentsApiClient,")}`, false],
    ["last ANSWER line wins", `ANSWER: apps=X | teams=Y | counts=1,1\n${prose}${line}`, true],
  ];
  let failed = 0;
  for (const [name, answer, want] of cases) {
    const s = scoreExact(t, answer);
    const ok = s.correct === want;
    if (!ok) failed++;
    console.log(`${ok ? "ok  " : "FAIL"} ${name}: correct=${s.correct} jaccard=${s.jaccard!.toFixed(2)}`);
  }
  const miss = scoreExact(t, "no line");
  if (miss.jaccard !== 0) { failed++; console.log("FAIL missing line must have jaccard 0"); }
  // the heuristic for old answers: list items under the "affected" heading, nothing from the teams section or the prose
  const old = `**LedgerService down: 8 applications and 3 teams affected**\n\nAffected applications:\n- PaymentGateway \u2014 calls LedgerService\n- RefundService\n- InvoiceWorker\n- PaymentsApi\n- ReturnsApi\n- CheckoutApi\n- WebShop\n- MobileBff\n\nTeams:\n- Billing team (PaymentGateway)\n- Ordering team\n- Storefront team\n\nOrderService is not affected.`;
  const h = scoreExactHeuristic(t, old);
  const hok = h.correct && h.heuristic === true;
  if (!hok) failed++;
  console.log(`${hok ? "ok  " : "FAIL"} heuristic on an old list answer: correct=${h.correct}`);
  return failed ? 1 : 0;
}

// ------------------------------------------------------------------ rescore
// Recompute `correct` and `jaccard` of the exact (blast) rows of an existing run with the current scorer and rewrite
// summary.md. An answer with an ANSWER: line is scored strictly; one without is scored by the heuristic (list items under the
// "affected" heading) and flagged `rescored_heuristic: true`. Writes into --out when given, else in place.
function rescore(dir: string): number {
  const src = resolve(dir);
  const rows: Row[] = readFileSync(join(src, "results.jsonl"), "utf8").split("\n").filter((l) => l.trim()).map((l) => JSON.parse(l));
  const byId = new Map(ALL_TASKS.map((t) => [t.id, t]));
  const exactRate = (rs: Row[]) => (rs.length ? rs.filter((r) => r.correct).length / rs.length : NaN);
  const blastRows = (rs: Row[]) => rs.filter((r) => byId.get(r.task)?.check === "exact");
  const before = rows.map((r) => ({ ...r }));
  let heuristic = 0, strict = 0;
  for (const r of rows) {
    const t = byId.get(r.task);
    if (t?.check !== "exact") continue;
    const sc = parseAnswerLine(r.answer) ? scoreExact(t, r.answer) : scoreExactHeuristic(t, r.answer);
    r.correct = !r.is_error && sc.correct;
    r.jaccard = sc.jaccard;
    if (sc.heuristic) { r.rescored_heuristic = true; heuristic++; } else { delete r.rescored_heuristic; strict++; }
  }
  const out = resolve(String(args.out ?? src));
  mkdirSync(out, { recursive: true });
  writeFileSync(join(out, "results.jsonl"), rows.map((x) => JSON.stringify(x)).join("\n") + "\n");
  const arms = ["bare", "baseline", "cli", "cli-hybrid", "static", "codegraph"].filter((a) => rows.some((r) => r.arm === a));
  const ctx: Ctx = {
    model: rows[0]?.model ?? MODEL, repeats: Math.max(1, ...rows.map((r) => r.repeat)), arms,
    tasks: ALL_TASKS.filter((t) => rows.some((r) => r.task === t.id)),
    note: `Rescored from \`${src}\`: blast rows use the ANSWER: line when present (${strict}), else a heuristic over the list items under the "affected" heading (${heuristic}, \`rescored_heuristic: true\`).`,
  };
  writeFileSync(join(out, "summary.md"), summarise(rows, ctx));
  console.log(`rescored ${strict + heuristic} blast row(s): ${strict} strict, ${heuristic} heuristic -> ${out}`);
  console.log("blast exact per arm (before -> after):");
  for (const arm of arms) {
    const b = blastRows(before.filter((r) => r.arm === arm)), a = blastRows(rows.filter((r) => r.arm === arm));
    if (a.length) console.log(`  ${arm}: ${pct(exactRate(b))} (${b.filter((r) => r.correct).length}/${b.length}) -> ${pct(exactRate(a))} (${a.filter((r) => r.correct).length}/${a.length})`);
  }
  return 0;
}

// ------------------------------------------------------------------ main
async function main() {
  console.log(`# ${TASKS.length} task(s) x ${ARMS.length} arm(s) x ${REPEATS} repeat(s) = ${TASKS.length * ARMS.length * REPEATS} runs, model ${MODEL}`);
  console.log(`# out ${OUT}`);
  if (DRY) {
    if (ARMS.includes("cli")) {
      console.log(`\n# once: haya wrapper ${join(BIN, "haya")} -> dotnet ${TOOL_DLL} "$@"`);
      console.log(`# once: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "index", "--index", INDEX_DIR, "<50 app .sln files>"])})  # then strip the absolute path from index.json`);
    }
    if (ARMS.includes("cli-hybrid")) {
      console.log(`\n# once: haya wrapper ${join(BIN_HYBRID, "haya")} -> FERRET_OFFLINE=1 dotnet ${TOOL_DLL} "$@"`);
      console.log(`# once: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "index", "--search", "hybrid", "--index", INDEX_HYBRID_DIR, "<50 app .sln files>"])})  # downloads the semantic model once into the per-user cache; then strip the absolute path from index.json`);
    }
    if (ARMS.includes("codegraph")) {
      console.log(`\n# once: codegraph wrapper ${join(BIN, "codegraph")} -> ${CODEGRAPH_BIN} "$@" (CODEGRAPH_TELEMETRY=0 DO_NOT_TRACK=1)`);
      console.log(`# once: filtered copy of sample-data -> ${CG_SRC}; (cd there && ${CODEGRAPH_BIN} init .); keep .codegraph/ as ${CG_INDEX}`);
    }
    if (ARMS.includes("static")) console.log(`# once, per system dir: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "describe", "-d", "members", "-f", "yaml", "-o", join(ARCH_DIR, "<system>.yaml"), "<system>/<App>/<App>.sln ..."])})`);
    for (const t of TASKS) for (const arm of ARMS) for (let r = 1; r <= REPEATS; r++) {
      console.log(`\n# ${t.id} ${t.kind} arm=${arm} repeat=${r}`);
      console.log(`#   work dir: copy of evals/sample-data without ${[...EXCLUDE].join(", ")}; CLAUDE.md from evals/arms/${arm}` +
        (arm === "bare" ? "; every Haya attribute and using stripped from the .cs files" : arm === "cli" ? "; .haya/index from the cached index; PATH has the haya wrapper" : arm === "cli-hybrid" ? "; .haya/index from the cached hybrid index; PATH has the offline haya wrapper" : arm === "static" ? "; architecture/ from the cached describe files" : arm === "codegraph" ? "; .codegraph/ from the cached index; PATH has the codegraph wrapper" : ""));
      console.log(`(cd <workdir> && CLAUDE_CODE_DISABLE_AUTO_MEMORY=1${arm === "cli" || arm === "codegraph" ? ` PATH=${BIN}:$PATH` : arm === "cli-hybrid" ? ` PATH=${BIN_HYBRID}:$PATH` : ""} ${show(claudeArgv(t, arm))})`);
    }
    return;
  }
  mkdirSync(OUT, { recursive: true });
  if (ARMS.includes("cli")) { ensureWrapper(); ensureIndex(); }
  if (ARMS.includes("cli-hybrid")) { ensureHybridWrapper(); ensureIndex(true); }
  if (ARMS.includes("codegraph")) { ensureCodegraphWrapper(); ensureCodegraph(); }
  if (ARMS.includes("static")) ensureArchitecture();

  const rows: Row[] = [];
  const out = join(OUT, "results.jsonl");
  writeFileSync(out, "");
  let i = 0;
  const total = TASKS.length * ARMS.length * REPEATS;
  for (let r = 1; r <= REPEATS; r++) for (const t of TASKS) for (const arm of ARMS) {
    i++;
    process.stdout.write(`[${i}/${total}] ${t.id} ${arm} #${r} ... `);
    const row = await runOne(t, arm, r);
    rows.push(row);
    writeFileSync(out, rows.map((x) => JSON.stringify(x)).join("\n") + "\n");
    console.log(`${row.correct ? "correct" : row.error ? `ERROR ${row.error.slice(0, 80)}` : "wrong"}  $${f(row.cost_usd ?? NaN, 4)}  ${row.turns ?? "-"} turns  ${row.tool_calls} tool calls`);
  }
  writeFileSync(join(OUT, "summary.md"), summarise(rows));
  console.log(`\nWrote ${out} and ${join(OUT, "summary.md")}`);
}
if (typeof args.rescore === "string") process.exit(rescore(args.rescore));
if (args.validate) process.exit(validate());
if (args.selftest) process.exit(selftest());
await main();
