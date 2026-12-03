#!/usr/bin/env bun
// Eval runner: does a coding agent answer code and architecture questions better or cheaper with `haya query`?
// See evals/README.md. No dependencies beyond Bun and the `claude` CLI.
import { stripHayaDir } from "./strip-haya.ts";
import { appsWithLifecycle, blast, callers, consumersOf, factRow, loadOrg, systemOf, systemOfFact, type Org } from "./blast-check.ts";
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
  --tiers <list>           easy,medium,hard (default all): keep only tasks of these tiers (applies on top of --tasks)
  --arms <list>            bare,baseline,cli,mcp,static,codegraph (default baseline,cli,static)
  --repeats <n>            runs per task and arm (default 3)
  --model <id>             default claude-sonnet-5-5
  --out <dir>              default evals/results/<timestamp>/
  --max-budget <usd>       passed to claude --max-budget-usd, per run (default 1)
  --timeout <seconds>      per run (default 600)
  --tool <path>            Haya.Tool.dll (default src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll)
  --ferret-model-dir <dir> semantic model dir for cli-routed-sem (default ~/.cache/ferret/models/bge-small-en-v1.5-int8, or env FERRET_MODEL_DIR)
  --keep                   keep the temp work dirs
  --dry-run                print the commands, run nothing
  --validate               check every task's expect against FACTS.md, the sample code and the describe files, then exit
  --selftest               unit-check the ANSWER-line scorer of every format on hand-written answers, then exit
  --rescore <results dir>  rescore <dir>/results.jsonl with the current scorer and rewrite summary.md, results.jsonl and flips.tsv
                           (in place, or into --out; always pass --out for sets under evals/results). Per row: an ANSWER: line
                           -> scoring "strict"; blast without one -> "heuristic" (list items under the "affected" heading, kept
                           in the blast numbers and flagged); other formats without one -> "legacy" (old containment verdict
                           kept, plus preview_correct/preview_partial from a rough strict reading of the prose, for finding
                           flips to hand-check). jaccard is migrated to partial. Prints per-arm legacy vs preview accuracy.`);
  process.exit(0);
}
const ARMS = String(args.arms ?? "baseline,cli,static").split(",").map((s) => s.trim()).filter(Boolean);
for (const a of ARMS) if (!["bare", "baseline", "cli", "mcp", "static", "codegraph"].includes(a)) throw new Error(`Unknown arm ${a}`);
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
type Format = "location" | "app-team" | "app-external" | "apps" | "chain" | "blast" | "count" | "value";
type Tier = "easy" | "medium" | "hard";
const TIERS: Tier[] = ["easy", "medium", "hard"];
// `expect` per format (see tasks.yaml): location { file, class, members }, app-team { app, team }, app-external { app, external },
// apps { apps } (+ derive), chain { chain }, blast { apps, teams, counts: { apps, teams } } (+ root),
// count { count: <integer> }, value { value: "<text>", alt?: ["<text>", ...] }.
type Task = {
  id: string; tier: Tier; kind: string; target: string; prompt: string; format: Format; expect: any;
  fact?: string; subtype?: string; tags?: string[]; derive?: { relation: string; of: string }; root?: string;
};
// tasks.yaml is the easy tier (`tier` defaults to easy there); the other files set `tier:` on every task. Missing files are skipped.
const TASK_FILES = ["tasks.yaml", "tasks-arch-medium.yaml", "tasks-arch-hard.yaml", "tasks-code-medium.yaml", "tasks-code-hard.yaml"];
const TASK_SOURCE = new Map<string, string>(); // task id -> file it came from
const ALL_TASKS: Task[] = [];
for (const file of TASK_FILES) {
  const path = join(EVALS, file);
  if (!existsSync(path)) continue;
  const parsed = (Bun as any).YAML.parse(readFileSync(path, "utf8")) as any[];
  for (const t of parsed ?? []) {
    if (TASK_SOURCE.has(t.id)) throw new Error(`Duplicate task id ${t.id} (in ${TASK_SOURCE.get(t.id)} and ${file})`);
    if (t.tier === undefined && file === "tasks.yaml") t.tier = "easy";
    if (!TIERS.includes(t.tier)) throw new Error(`${file}: task ${t.id} has tier ${JSON.stringify(t.tier)} (want easy, medium or hard)`);
    TASK_SOURCE.set(t.id, file);
    ALL_TASKS.push(t as Task);
  }
}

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

type Score = { correct: boolean; partial: number; heuristic?: boolean };

// The strict final line of an answer: `ANSWER: key=value | key=value` (the last line starting with ANSWER:, markdown stripped).
const answerLine = (answer: string): string | null => {
  const lines = answer.split("\n").map((l) => l.trim().replace(/^[\s*_`>]+|[\s*_`]+$/g, "")).filter((l) => /^ANSWER:/i.test(l));
  return lines[lines.length - 1] ?? null;
};

// Blast answer: `ANSWER: apps=A, B | teams=T, U | counts=2,2`.
type Parsed = { apps: string[]; teams: string[]; counts: [number, number] };
const splitList = (s: string) => s.split(",").map((x) => x.trim().toLowerCase()).filter(Boolean);
// "Billing team" and "Billing" name the same team: owners only say "team" in the annotations, which the bare arm lacks.
const teamKey = (s: string) => s.trim().toLowerCase().replace(/\s+team$/, "");
function parseAnswerLine(answer: string): Parsed | null {
  const line = answerLine(answer);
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
// the list is an extra. Prose is ignored: only the ANSWER: line counts. Missing or malformed line: incorrect, partial 0.
function scoreExact(task: Task, answer: string): Score {
  const p = parseAnswerLine(answer);
  if (!p) return { correct: false, partial: 0 };
  const expected: string[] = task.expect.apps ?? [];
  const exp = new Set(expected.map((e) => e.trim().toLowerCase()));
  const got = new Set(p.apps);
  const expTeams = new Set((task.expect.teams ?? []).map(teamKey));
  const c = task.expect.counts ?? { apps: expected.length, teams: expTeams.size };
  const countsOk = p.counts[0] === c.apps && p.counts[1] === c.teams && p.counts[0] === got.size && p.counts[1] === new Set(p.teams).size;
  return { correct: sameSet(exp, got) && sameSet(expTeams, new Set(p.teams)) && countsOk, partial: jaccardOf(exp, got) };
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
function heuristicApps(answer: string, vocab: string[] = APPS(), skipProducers = false): Set<string> {
  const isItem = (l: string) => /^\s*(?:[-*\u2022]|\d+[.)])\s+/.test(l);
  const lines = answer.split("\n");
  const isTeams = (l: string) => !isItem(l) && /^\s*(?:#+\s*|\*\*|\|)?\s*(?:affected |owning |impacted |the )?teams?\b[^.]{0,40}$/i.test(l);
  let start = lines.findIndex((l) => !isItem(l) && /affected/i.test(l));
  if (start < 0) start = Math.max(-1, lines.findIndex(isItem) - 1);
  const found = new Set<string>();
  const names = (text: string) => vocab.filter((n) => mentionsApp(text, n));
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
  if (items === 0 || found.size === 0) { // no list (or none naming an app): every app named before the teams heading
    const end = lines.findIndex((l) => /^\s*(?:#+\s*|\*\*)?teams?\b/i.test(l));
    const prose = lines.slice(0, end < 0 ? lines.length : end).filter((l) => !skipProducers || !/\b(?:producer|publishes|publishers?|not a consumer)\b/i.test(l));
    for (const n of names(prose.join("\n"))) found.add(n.toLowerCase());
  }
  return found;
}
function scoreExactHeuristic(task: Task, answer: string): Score {
  const exp = new Set((task.expect.apps ?? []).map((e: string) => e.toLowerCase()));
  const root = (task.root ?? "").toLowerCase();
  const got = heuristicApps(answer);
  got.delete(root); // old answers mention the root in prose; the heuristic does not hold that against them
  const c = task.expect.counts ?? { apps: exp.size, teams: (task.expect.teams ?? []).length };
  const countsOk = statesCount(answer, c.apps, "(?:applications?|apps?)") && statesCount(answer, c.teams, "teams?");
  return { correct: sameSet(exp, got) && countsOk, partial: jaccardOf(exp, got), heuristic: true };
}

// ---- strict ANSWER-line scoring for every format: one generic scorer over the FORMATS table
let orgCache: Org | undefined;
const ORG = () => (orgCache ??= loadOrg());

const cleanName = (s: string) => s.trim().replace(/[`*]/g, "").replace(/\(\s*\)$/, "").trim();
// class, external system or chain element: case-insensitive, backticks and a trailing `()` ignored
const nameKey = (s: string) => cleanName(s).toLowerCase();
const squash = (s: string) => s.toLowerCase().replace(/[_\-\s]/g, "");
// an external system by name or by index id (`sys:twilio`, `sys:payment_provider`): `sys:` prefix dropped, `_`, `-` and spaces ignored
const systemKey = (s: string) => squash(cleanName(s).replace(/^sys:/i, ""));
// An app by name, or by index id (`app:billing_payments_api`): `app:` prefix and leading `<system>_` dropped, `_`, `-` and spaces
// ignored. Unknown names stay as they are (lower case), so `PaymentsApiClient` is not `PaymentsApi`.
function appKey(v: string): string {
  const lc = cleanName(v).toLowerCase();
  const names = APPS();
  const direct = names.find((n) => n.toLowerCase() === lc);
  if (direct) return lc;
  let id = lc.replace(/^app:/, "");
  for (const sys of new Set([...ORG().system.values()].map((x) => x.toLowerCase().replace(/[\s-]+/g, "_")))) {
    if (id.startsWith(sys + "_")) { id = id.slice(sys.length + 1); break; }
  }
  const hit = names.find((n) => squash(n) === squash(id));
  return hit ? hit.toLowerCase() : lc;
}
// `./`, `evals/sample-data/`, backslashes, `:line`, `:line-line` and `#Lnn` dropped
function pathKey(s: string): string {
  const p = s.trim().replace(/[`*]/g, "").replaceAll("\\", "/").replace(/^(?:\.\/)+/, "")
    .replace(/(?::\d+(?:-\d+)?|#L\d+(?:-L?\d+)?)$/i, "").replace(/^(?:\.\/)+/, "").replace(/^evals\/sample-data\//i, "");
  return p.toLowerCase();
}
// the answer path ends with the expected one on a segment boundary
const pathOk = (got: string, exp: string) => got === exp || got.endsWith("/" + exp);
// `Class.Member`, `Class::Member`, `Class.Member()` or a bare `Class`
function symbolKey(s: string): { cls: string; member?: string } {
  const c = s.trim().replace(/[`*]/g, "").replace(/\([^)]*\)\s*$/, "").trim().toLowerCase();
  const parts = c.split(/::|\./).filter(Boolean);
  if (parts.length === 0) return { cls: "" };
  if (parts.length === 1) return { cls: parts[0] };
  return { cls: parts[parts.length - 2], member: parts[parts.length - 1] };
}
const setOf = (v: string, key: (x: string) => string): Set<string> =>
  cleanName(v).toLowerCase() === "none" ? new Set() : new Set(v.split(",").map(key).filter(Boolean));
const chainKey = (v: string): string[] => v.split(/\s*(?:->|→|>)\s*/).map(nameKey).filter(Boolean);
// count: digits only (null = not an integer, a format failure). value: the raw text (compared by valueOk).
const intKey = (s: string): number | null => {
  const m = /^[\s`'"*]*(\d+)[\s`'"*]*$/.exec(s);
  return m ? Number(m[1]) : null;
};
const rawKey = (s: string) => s.trim();
// value normalisation: trim, backticks/quotes/`*` stripped, lower case, whitespace collapsed, trailing `.` dropped
const valueNorm = (s: string) => s.replace(/[`'"*]/g, "").trim().toLowerCase().replace(/\s+/g, " ").replace(/\.$/, "").trim();
const UNIT_ALIAS: Record<string, string> = {
  s: "s", sec: "s", secs: "s", second: "s", seconds: "s", ms: "ms", msec: "ms", millisecond: "ms", milliseconds: "ms",
  m: "min", min: "min", mins: "min", minute: "min", minutes: "min", h: "h", hr: "h", hrs: "h", hour: "h", hours: "h",
  d: "d", day: "d", days: "d", b: "b", byte: "b", bytes: "b", kb: "kb", kilobyte: "kb", kilobytes: "kb",
  mb: "mb", megabyte: "mb", megabytes: "mb", gb: "gb", gigabyte: "gb", gigabytes: "gb", "%": "%", percent: "%",
};
// "30", "30.0", "30s", "30 seconds", "1,000 ms" -> { num, unit } (unit "" when none or a count noun); anything else -> null
function valueNum(s: string): { num: number; unit: string } | null {
  const m = /^(-?\d+(?:,\d{3})*(?:\.\d+)?|-?\.\d+)\s*([a-z%]+(?: [a-z%]+)*)?$/.exec(valueNorm(s));
  if (!m) return null;
  // Words after the number: a word that is not a measurement unit ("items", "invoices", "euro cents") is a count noun, not
  // part of the value. One measurement unit among them is the unit; two different ones are not a plain number.
  const units = new Set((m[2] ?? "").split(" ").filter(Boolean).map((w) => UNIT_ALIAS[w]).filter(Boolean));
  if (units.size > 1) return null;
  return { num: Number(m[1].replace(/,/g, "")), unit: [...units][0] ?? "" };
}
// numeric values are equal when the numbers are and the normalised units are (none equals none); other text must be equal
function valueOk(got: string, want: string): boolean {
  const g = valueNum(got), w = valueNum(want);
  if (g && w) return g.num === w.num && g.unit === w.unit;
  return valueNorm(got) === valueNorm(want);
}
const FIELD = {
  path: pathKey, symbol: symbolKey, app: appKey, team: teamKey, name: nameKey, system: systemKey,
  appset: (v: string) => setOf(v, appKey), chain: chainKey, int: intKey, raw: rawKey,
} as const;
type FieldType = keyof typeof FIELD;

function lcs(a: string[], b: string[]): number {
  const m = Array.from({ length: a.length + 1 }, () => new Array<number>(b.length + 1).fill(0));
  for (let i = 1; i <= a.length; i++) for (let j = 1; j <= b.length; j++)
    m[i][j] = a[i - 1] === b[j - 1] ? m[i - 1][j - 1] + 1 : Math.max(m[i - 1][j], m[i][j - 1]);
  return m[a.length][b.length];
}
const fieldsRight = (...ok: boolean[]) => ({ correct: ok.every(Boolean), partial: ok.filter(Boolean).length / ok.length });

type FormatSpec = {
  template: string; hint?: string; fields: Record<string, FieldType>;
  score: (expect: any, got: any) => { correct: boolean; partial: number };
};
const FORMATS: Record<Format, FormatSpec> = {
  location: {
    template: "ANSWER: file=<path> | symbol=<Class.Member>", hint: "Give the path relative to the repository root.",
    fields: { file: "path", symbol: "symbol" },
    score: (e, g) => {
      const file = pathOk(g.file, pathKey(e.file)), cls = g.symbol.cls === nameKey(e.class);
      const member = g.symbol.member !== undefined && e.members.some((m: string) => nameKey(m) === g.symbol.member);
      return { correct: file && cls, partial: (Number(file) + Number(cls) + Number(member)) / 3 };
    },
  },
  "app-team": {
    template: "ANSWER: app=<app> | team=<team>", fields: { app: "app", team: "team" },
    score: (e, g) => fieldsRight(g.app === appKey(e.app), g.team === teamKey(e.team)),
  },
  "app-external": {
    template: "ANSWER: app=<app> | external=<system>", fields: { app: "app", external: "system" },
    score: (e, g) => fieldsRight(g.app === appKey(e.app), g.external === systemKey(e.external)),
  },
  apps: {
    template: "ANSWER: apps=<comma-separated app names, or none>", hint: "Use app names; write none if there are none.",
    fields: { apps: "appset" },
    score: (e, g) => {
      const exp = new Set<string>(e.apps.map(appKey));
      return { correct: sameSet(exp, g.apps), partial: jaccardOf(exp, g.apps) };
    },
  },
  chain: {
    template: "ANSWER: chain=<Start> > <A> > ... > <End>", fields: { chain: "chain" },
    score: (e, g) => {
      const exp: string[] = e.chain.map(nameKey);
      const same = exp.length === g.chain.length && exp.every((x, i) => x === g.chain[i]);
      return { correct: same, partial: lcs(exp, g.chain) / Math.max(exp.length, g.chain.length) };
    },
  },
  blast: {
    template: "ANSWER: apps=<comma-separated app names> | teams=<comma-separated team names> | counts=<apps>,<teams>",
    fields: {}, // parsed by parseAnswerLine, scored by scoreExact
    score: () => { throw new Error("blast is scored by scoreExact"); },
  },
  count: {
    template: "ANSWER: count=<integer>", hint: "Give a whole number, digits only.",
    fields: { count: "int" },
    score: (e, g) => { const ok = g.count === Number(e.count); return { correct: ok, partial: ok ? 1 : 0 }; },
  },
  value: {
    template: "ANSWER: value=<text>", hint: "Give just the value, with its unit if it has one.",
    fields: { value: "raw" },
    score: (e, g) => {
      const ok = [e.value, ...(e.alt ?? [])].some((w: string) => valueOk(g.value, String(w)));
      return { correct: ok, partial: ok ? 1 : 0 };
    },
  },
};

// The prompt the agent sees: the question, then the same answer-line sentence for every arm. The blast tasks reproduce their
// earlier prompts byte for byte (--validate checks the hashes), so their results stay comparable with older runs.
const composePrompt = (t: Task): string => {
  const f = FORMATS[t.format];
  return `${t.prompt} Finish with exactly one final line in this format: \`${f.template}\`${f.hint ? " " + f.hint : ""}`;
};

// Typed fields of the ANSWER: line, or null when the line is missing or lacks a key (blast: see parseAnswerLine).
function parseAnswer(answer: string, format: Format): Record<string, any> | null {
  const line = answerLine(answer);
  if (!line) return null;
  if (format === "blast") return parseAnswerLine(answer);
  const kv = new Map<string, string>();
  // a value may itself contain `|`: take everything after `value=`
  const vm = format === "value" ? /^ANSWER:\s*value=(.*)$/i.exec(line) : null;
  if (vm) kv.set("value", vm[1].trim());
  else for (const part of line.replace(/^ANSWER:\s*/i, "").split("|")) {
    const i = part.indexOf("=");
    if (i > 0) kv.set(part.slice(0, i).trim().toLowerCase(), part.slice(i + 1).trim());
  }
  const got: Record<string, any> = {};
  for (const [key, type] of Object.entries(FORMATS[format].fields)) {
    const raw = kv.get(key);
    if (!raw) return null;
    got[key] = FIELD[type](raw);
    if (got[key] === null) return null;
  }
  return got;
}

// The old containment check (every term appears in the answer, case-insensitive, `\` as `/`), kept as `correct_containment` so
// old verdicts stay reproducible. Terms are derived from `expect`; the chain terms are the names the question does not give.
function containmentTerms(t: Task): string[] | null {
  const e = t.expect;
  switch (t.format) {
    case "location": return [e.file, e.class];
    case "app-team": return [e.app, e.team.replace(/\s+team$/i, "")];
    case "app-external": return [e.app, e.external];
    case "apps": return e.apps;
    case "chain": return e.chain.slice(1).filter((n: string) => !new RegExp(`\\b${escapeRe(n)}\\b`, "i").test(t.prompt));
    case "blast": case "count": case "value": return null;
  }
}
function containment(t: Task, answer: string): boolean | null {
  const terms = containmentTerms(t);
  if (!terms) return null;
  const a = norm(answer);
  return terms.every((x) => a.includes(norm(x)));
}

type TaskScore = { correct: boolean; partial: number; format_ok: boolean; correct_containment: boolean | null };
function scoreTask(task: Task, answer: string): TaskScore {
  const cc = containment(task, answer);
  const got = parseAnswer(answer, task.format);
  if (!got) return { correct: false, partial: 0, format_ok: false, correct_containment: cc };
  const s = task.format === "blast" ? scoreExact(task, answer) : FORMATS[task.format].score(task.expect, got);
  return { correct: s.correct, partial: s.partial, format_ok: true, correct_containment: cc };
}

const wanted = String(args.tasks ?? "all");
const WANTED_TIERS = String(args.tiers ?? "all") === "all" ? TIERS : String(args.tiers).split(",").map((s) => s.trim()).filter(Boolean);
for (const t of WANTED_TIERS) if (!TIERS.includes(t as Tier)) throw new Error(`Unknown tier ${t} (want easy, medium, hard)`);
const TASKS = (wanted === "all"
  ? ALL_TASKS
  : wanted.split(",").map((id) => {
      const t = ALL_TASKS.find((x) => x.id === id.trim());
      if (!t) throw new Error(`Unknown task ${id}`);
      return t;
    })).filter((t) => WANTED_TIERS.includes(t.tier));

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
// ferret (ranked lexical/semantic code search), a global dotnet tool, for the cli-routed-sem arm. Its index lives in a cache
// dir keyed by the search root, so each run gets its own cache dir (outside the work dir), prebuilt before claude starts.
const FERRET_MODEL_DIR = resolve(String(args["ferret-model-dir"] ?? process.env.FERRET_MODEL_DIR ??
  join(process.env.HOME ?? "", ".cache/ferret/models/bge-small-en-v1.5-int8")));
const FERRET_CACHES = new Map<string, string>(); // work dir -> its ferret cache dir
const ferretEnv = (cache: string): Record<string, string> => ({ FERRET_CACHE_DIR: cache, FERRET_MODEL_DIR, FERRET_OFFLINE: "1" });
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
  // The cache is read from the harness dir through HAYA_CACHE__PATH, not copied into the work dir, so the agent's Grep and Glob
  // cannot see Haya's data (the cli and mcp arms are symmetric either way). Reads only; parallel runs can share it.
  writeFileSync(p, `#!/bin/sh\nexport HAYA_CACHE__PATH=${q(INDEX_DIR)}\nexec dotnet ${q(TOOL_DLL)} "$@"\n`);
  chmodSync(p, 0o755);
}
// The mcp arm: one server config per session, in the cache dir. The server runs with the work dir as cwd (claude's cwd), so
// `haya mcp` reads the cache through HAYA_CACHE__PATH (set by the wrapper), exactly like the cli arm. It reuses the cli wrapper (so ensureWrapper runs first).
const MCP_CONFIG = join(CACHE, "mcp-haya.json");
const MCP_LOG = join(CACHE, "mcp-server.log");
const MCP_TOOLS = ["find", "show", "relations", "impact"].map((t) => `mcp__haya__${t}`);
function ensureMcpConfig() {
  mkdirSync(CACHE, { recursive: true });
  // The server's stderr is invisible to the agent and to claude, so a crash leaves no trace. This wrapper appends it, with a start
  // line (time, pid, cwd = the work dir of the run), to <out>/_cache/mcp-server.log. It still `exec`s, so claude's kill reaches dotnet.
  const p = join(BIN, "haya-mcp");
  writeFileSync(p, `#!/bin/sh\necho "--- $(date +%H:%M:%S) pid $$ cwd $PWD" >> ${q(MCP_LOG)}\nexec ${q(join(BIN, "haya"))} mcp "$@" 2>> ${q(MCP_LOG)}\n`);
  chmodSync(p, 0o755);
  writeFileSync(MCP_CONFIG, JSON.stringify({ mcpServers: { haya: { command: p, args: [] } } }, null, 2) + "\n");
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
function ensureIndex(_hybrid = false) {
  const dir = INDEX_DIR;
  if (existsSync(join(dir, "index.json"))) return;
  console.log("Building the haya cache (once, about 40 s)...");
  mkdirSync(dir, { recursive: true });
  sh(["dotnet", TOOL_DLL, "cache", "build", "--cache", dir, ...appSolutions()], SAMPLE);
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

function ensureFerret() {
  if (!existsSync(join(FERRET_MODEL_DIR, "model_quantized.onnx")))
    throw new Error(`ferret semantic model not found: ${join(FERRET_MODEL_DIR, "model_quantized.onnx")} is missing (set --ferret-model-dir or FERRET_MODEL_DIR)`);
  const r = Bun.spawnSync(["ferret", "--version"], { stdout: "pipe", stderr: "pipe" });
  if (r.exitCode !== 0) throw new Error("ferret not found on PATH (dotnet tool install -g ferret)");
}

function prepareWorkDir(arm: string): string {
  const dir = mkdtempSync(join(tmpdir(), `haya-eval-${arm}-`));
  cpSync(SAMPLE, dir, { recursive: true, preserveTimestamps: true, filter: (src) => !EXCLUDE.has(basename(src)) });
  if (arm === "bare") stripHayaDir(dir); // no Haya annotations anywhere in the code
  cpSync(join(EVALS, "arms", arm, "CLAUDE.md"), join(dir, "CLAUDE.md"));
  // cli, mcp and the routed arms read INDEX_DIR through the wrapper's HAYA_CACHE__PATH; nothing Haya-owned is copied in
    if (arm === "codegraph") cpSync(CG_INDEX, join(dir, ".codegraph"), { recursive: true });
  if (arm === "static") cpSync(ARCH_DIR, join(dir, "architecture"), { recursive: true });
  if (arm === "cli-routed-sem") {
    // prebuilt here, before claude is spawned, so it is not part of the run's duration or cost
    const cache = mkdtempSync(join(tmpdir(), "haya-eval-ferret-cache-"));
    FERRET_CACHES.set(dir, cache);
    const r = Bun.spawnSync(["ferret", "--index", "--sem", "."], { cwd: dir, env: { ...(process.env as Record<string, string>), ...ferretEnv(cache) }, stdout: "pipe", stderr: "pipe" });
    if (r.exitCode !== 0) throw new Error(`ferret index build failed: ${r.stderr.toString().slice(0, 500)}`);
  }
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
  if (arm === "cli" || arm === "cli-hybrid" || arm === "cli-routed" || arm === "cli-routed-sem") { tools.push("Bash"); allowed.push("Bash(haya *)"); }
  if (arm === "cli-routed-sem") allowed.push("Bash(ferret *)");
  if (arm === "mcp") allowed.push(...MCP_TOOLS); // no Bash tool: the server is the only way to Haya's data
  if (arm === "codegraph") { tools.push("Bash"); allowed.push("Bash(codegraph *)"); }
  // dontAsk still auto-approves read-only shell commands (cat, sed, ls, ...), which would give the Bash arms extra file
  // access. Deny them in every arm so the only file access is Read/Grep/Glob plus the arm's own CLI.
  const denied = READ_ONLY_SHELL.flatMap((c) => [`Bash(${c})`, `Bash(${c} *)`]);
  const argv = [
    "claude", "-p", composePrompt(task),
    "--output-format", "stream-json", "--verbose",
    "--model", MODEL,
    "--tools", tools.join(","),
    "--allowedTools", allowed.join(","),
    "--disallowedTools", denied.join(","),
    "--permission-mode", "dontAsk",
    "--setting-sources", "project",
    ...(arm === "mcp" ? ["--mcp-config", MCP_CONFIG] : []),
    "--strict-mcp-config",
    "--disable-slash-commands",
    "--no-session-persistence",
  ];
  if (MAX_BUDGET !== "0") argv.push("--max-budget-usd", MAX_BUDGET);
  return argv;
}
function claudeEnv(arm: string, ferretCache?: string): Record<string, string> {
  const env: Record<string, string> = { ...(process.env as Record<string, string>), CLAUDE_CODE_DISABLE_AUTO_MEMORY: "1" };
  if (arm === "cli" || arm === "codegraph" || arm === "cli-routed" || arm === "cli-routed-sem") env.PATH = `${BIN}:${env.PATH}`;
  if (arm === "cli-hybrid") env.PATH = `${BIN_HYBRID}:${env.PATH}`;
  if (arm === "cli-routed-sem") Object.assign(env, ferretEnv(ferretCache!));
  return env;
}

// ------------------------------------------------------------------ one run
type Row = {
  task: string; kind: string; tier?: string; arm: string; repeat: number; model: string; correct: boolean; partial: number | null; format_ok: boolean; correct_containment: boolean | null; scoring: "strict" | "legacy" | "heuristic"; answer: string;
  is_error: boolean; cost_usd: number | null; turns: number | null; duration_ms: number | null;
  input_tokens: number; output_tokens: number; cache_creation_tokens: number; cache_read_tokens: number; total_tokens: number;
  tool_calls: number; tool_errors: number; error_kinds?: Record<string, number>; haya_calls: number; mcp_calls?: number; codegraph_calls?: number; ferret_calls?: number; tools: Record<string, number>; stop_reason?: string; error?: string; rescored_heuristic?: boolean;
  jaccard?: number | null; // rows from before `partial`
  preview_correct?: boolean; preview_partial?: number; preview_line?: string | null; // legacy and heuristic rows: rough strict reading of the old prose answer
};

// Buckets a failed tool result by its text, so a high tool_errors count says what went wrong (ambiguous names, unknown names, a
// dead server, a denied command) without reading transcripts. Wording follows `haya` and `haya mcp`; anything else is "other".
function errorKind(text: string): string {
  const t = text.trimStart();
  if (/^Ambiguous\b/i.test(t)) return "ambiguous";
  if (/^No (app|system|owner|type|match)\b|^Nothing found|^Not found/i.test(t)) return "not-found";
  if (/Connection closed|MCP error|server .*(exited|disconnected)/i.test(t)) return "server-down";
  if (/denied|not allowed|permission/i.test(t)) return "denied";
  if (/^Cache is building|no cache|haya cache build/i.test(t)) return "cache";
  if (/Unknown|invalid|must be|required/i.test(t)) return "bad-args";
  return "other";
}
const resultText = (c: any) => (typeof c === "string" ? c : Array.isArray(c) ? c.map((x: any) => x?.text ?? "").join(" ") : "");

// Counts one tool_use block: totals, per-tool, and the Haya calls (a Bash `haya ...` command, or an mcp__haya__* tool, which
// also counts as an mcp call). Takes only Row's counters so --selftest can drive it.
type Counters = Pick<Row, "tool_calls" | "tools" | "haya_calls" | "mcp_calls" | "ferret_calls" | "codegraph_calls">;
function countToolUse(c: Counters, b: { name: string; input?: any }) {
  c.tool_calls++;
  c.tools[b.name] = (c.tools[b.name] ?? 0) + 1;
  const cmd = String(b.input?.command ?? "");
  if (b.name === "Bash" && /(^|[\s;&|(])haya\s/.test(cmd)) c.haya_calls++;
  if (b.name.startsWith("mcp__haya__")) { c.haya_calls++; c.mcp_calls = (c.mcp_calls ?? 0) + 1; }
  if (b.name === "Bash" && /(^|[\s;&|(])ferret\s/.test(cmd)) c.ferret_calls = (c.ferret_calls ?? 0) + 1;
  if (b.name === "Bash" && /(^|[\s;&|(])codegraph\s/.test(cmd)) c.codegraph_calls = (c.codegraph_calls ?? 0) + 1;
}

async function runOne(task: Task, arm: string, repeat: number): Promise<Row> {
  const work = prepareWorkDir(arm);
  const argv = claudeArgv(task, arm);
  const base: Row = {
    task: task.id, kind: task.kind, tier: task.tier, arm, repeat, model: MODEL, correct: false, partial: null, format_ok: false, correct_containment: null, scoring: "strict", answer: "", is_error: true,
    cost_usd: null, turns: null, duration_ms: null, input_tokens: 0, output_tokens: 0, cache_creation_tokens: 0,
    cache_read_tokens: 0, total_tokens: 0, tool_calls: 0, tool_errors: 0, haya_calls: 0, mcp_calls: 0, codegraph_calls: 0, ferret_calls: 0, tools: {},
  };
  try {
    const proc = Bun.spawn(argv, { cwd: work, env: claudeEnv(arm, FERRET_CACHES.get(work)), stdout: "pipe", stderr: "pipe", stdin: "ignore" });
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
          toolNames.set(b.id, b.name);
          countToolUse(base, b);
        }
      } else if (m.type === "user") {
        for (const b of Array.isArray(m.message?.content) ? m.message.content : []) {
          if (b.type === "tool_result" && b.is_error) {
            base.tool_errors++;
            const k = errorKind(resultText(b.content));
            (base.error_kinds ??= {})[k] = (base.error_kinds[k] ?? 0) + 1;
          }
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
    const sc = scoreTask(task, base.answer);
    base.correct = !base.is_error && sc.correct;
    base.partial = sc.partial;
    base.format_ok = sc.format_ok;
    base.correct_containment = sc.correct_containment;
  } catch (e: any) {
    base.error = String(e?.message ?? e).slice(0, 500);
  } finally {
    if (!KEEP) {
      rmSync(work, { recursive: true, force: true });
      const fc = FERRET_CACHES.get(work);
      if (fc) rmSync(fc, { recursive: true, force: true });
    } else console.log(`  kept ${work}`);
  }
  return base;
}

// ------------------------------------------------------------------ summary
const mean = (xs: number[]) => (xs.length ? xs.reduce((a, b) => a + b, 0) / xs.length : NaN);
const f = (n: number, d = 2) => (Number.isFinite(n) ? n.toFixed(d) : "-");
const pct = (n: number) => (Number.isFinite(n) ? `${(n * 100).toFixed(0)}%` : "-");

type Ctx = { model: string; repeats: number; arms: string[]; tasks: Task[]; note?: string };
const RUN_CTX = (): Ctx => ({ model: MODEL, repeats: REPEATS, arms: ARMS, tasks: TASKS });

function summarise(allRows: Row[], ctx: Ctx = RUN_CTX()): string {
  let rows = allRows;
  const { arms: ARMS, tasks: TASKS } = ctx;
  const lines: string[] = [];
  lines.push(`# Eval summary`, "", `Model \`${ctx.model}\`, ${rows.length} runs, ${ctx.repeats} repeat(s). Generated ${new Date().toISOString()}.`, "");
  if (ctx.note) lines.push(ctx.note, "");
  // Rows scored by the old containment check (`scoring: "legacy"`, or rows from before `scoring` that have no partial score)
  // are not comparable with strict ones: they stay out of every accuracy figure and are only counted.
  const isLegacy = (r: Row) => (r.scoring ? r.scoring === "legacy" : r.partial == null && r.jaccard == null);
  const legacyRows = rows.filter(isLegacy);
  const legacy = legacyRows.length;
  if (legacy) lines.push(`Note: ${legacy} of ${rows.length} row(s) are legacy containment-scored and are excluded from the strict accuracy, containment, format and partial-credit figures; they are listed separately under "Legacy rows".`, "");
  const heur = rows.filter((r) => r.scoring === "heuristic").length;
  if (heur) lines.push(`Note: ${heur} blast row(s) have no ANSWER: line (\`scoring: "heuristic"\`): they were read by a heuristic over the prose and are counted in the accuracy figures below as before; treat them as indicative.`, "");
  rows = rows.filter((r) => !isLegacy(r));
  const arms = ARMS.filter((a) => rows.some((r) => r.arm === a));
  // rows from before `tier` are easy (tasks.yaml)
  const tierOf = (r: Row) => r.tier ?? "easy";
  const tiers = TIERS.filter((t) => rows.some((r) => tierOf(r) === t));
  if (tiers.length) {
    lines.push("## Accuracy per tier (strict)", "", `| arm | ${tiers.join(" | ")} | all |`, `| --- | ${tiers.map(() => "---:").join(" | ")} | ---: |`);
    for (const arm of arms) {
      const cell = (rs: Row[]) => (rs.length ? `${pct(mean(rs.map((r) => (r.correct ? 1 : 0))))} (${rs.filter((r) => r.correct).length}/${rs.length})` : "-");
      lines.push(`| ${arm} | ${tiers.map((t) => cell(rows.filter((r) => r.arm === arm && tierOf(r) === t))).join(" | ")} | ${cell(rows.filter((r) => r.arm === arm))} |`);
    }
    lines.push("");
  }
  if (legacy) {
    // whole old set, never mixed into the strict figures: the containment verdict next to a rough strict reading of the prose
    const rate = (rs: Row[], g: (r: Row) => boolean | undefined) => pct(mean(rs.map((r) => (g(r) ? 1 : 0))));
    lines.push("## Legacy rows (containment vs preview strict)", "",
      "Rows from before the ANSWER: line. `legacy (containment)` is the old verdict (substring check). `preview strict` is a rough strict reading of the prose (first path and class, first app, first list of apps, first chain), only meant to find flips to hand-check.", "",
      "| arm | kind | runs | legacy (containment) | preview strict | preview partial | pass to fail | fail to pass |", "| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |");
    for (const arm of ARMS) for (const kind of ["localization", "system", "all"]) {
      const rs = legacyRows.filter((r) => r.arm === arm && (kind === "all" || r.kind === kind));
      if (!rs.length) continue;
      const pf = rs.filter((r) => r.correct && r.preview_correct === false).length, fp = rs.filter((r) => !r.correct && r.preview_correct).length;
      lines.push(`| ${arm} | ${kind} | ${rs.length} | ${rate(rs, (r) => r.correct)} | ${rate(rs, (r) => r.preview_correct)} | ${f(mean(rs.map((r) => r.preview_partial ?? 0)), 2)} | ${pf} | ${fp} |`);
    }
    lines.push("");
  }
  const stats = (rs: Row[]) => ({
    n: rs.length,
    acc: mean(rs.map((r) => (r.correct ? 1 : 0))),
    cont: mean(rs.filter((r) => r.correct_containment != null).map((r) => (r.correct_containment ? 1 : 0))),
    formatFail: rs.filter((r) => r.format_ok === false).length,
    cost: mean(rs.filter((r) => r.cost_usd != null).map((r) => r.cost_usd!)),
    tokens: mean(rs.map((r) => r.total_tokens)),
    out: mean(rs.map((r) => r.output_tokens)),
    turns: mean(rs.filter((r) => r.turns != null).map((r) => r.turns!)),
    tools: mean(rs.map((r) => r.tool_calls)),
    errs: mean(rs.map((r) => r.tool_errors)),
    haya: mean(rs.map((r) => r.haya_calls)),
    mcp: mean(rs.map((r) => r.mcp_calls ?? 0)),
    cg: mean(rs.map((r) => r.codegraph_calls ?? 0)),
    fe: mean(rs.map((r) => r.ferret_calls ?? 0)),
    secs: mean(rs.filter((r) => r.duration_ms != null).map((r) => r.duration_ms! / 1000)),
  });
  const showFerret = rows.some((r) => r.arm === "cli-routed-sem" || (r.ferret_calls ?? 0) > 0);
  lines.push("## Per arm and task kind", "",
    "| arm | kind | runs | accuracy (strict) | containment | format failures | mean cost (USD) | mean tokens (all) | mean output tokens | mean turns | mean tool calls | mean tool errors | mean haya calls | mean mcp calls | mean codegraph calls |" + (showFerret ? " mean ferret calls |" : "") + " mean secs |",
    "| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |" + (showFerret ? " ---: |" : "") + " ---: |");
  const table: Record<string, ReturnType<typeof stats>> = {};
  const kindsHere = [...["localization", "system"], ...new Set(rows.map((r) => r.kind).filter((k) => k !== "localization" && k !== "system"))];
  for (const arm of arms) for (const kind of [...kindsHere, "all"]) {
    const rs = rows.filter((r) => r.arm === arm && (kind === "all" || r.kind === kind));
    if (!rs.length) continue;
    const s = stats(rs);
    table[`${arm}/${kind}`] = s;
    lines.push(`| ${arm} | ${kind} | ${s.n} | ${pct(s.acc)} | ${pct(s.cont)} | ${s.formatFail} | ${f(s.cost, 4)} | ${f(s.tokens, 0)} | ${f(s.out, 0)} | ${f(s.turns, 1)} | ${f(s.tools, 1)} | ${f(s.errs, 1)} | ${f(s.haya, 1)} | ${f(s.mcp, 1)} | ${f(s.cg, 1)} |${showFerret ? ` ${f(s.fe, 1)} |` : ""} ${f(s.secs, 1)} |`);
  }
  if (tiers.length) {
    lines.push("", "## Per arm and tier", "",
      "| arm | tier | runs | accuracy (strict) | partial | mean cost (USD) | mean turns | mean tool calls | mean haya calls |", "| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
    for (const arm of arms) for (const tier of [...tiers, "all"]) {
      const rs = rows.filter((r) => r.arm === arm && (tier === "all" || tierOf(r) === tier));
      if (!rs.length) continue;
      const s = stats(rs);
      lines.push(`| ${arm} | ${tier} | ${s.n} | ${pct(s.acc)} | ${f(mean(rs.filter((r) => r.partial != null).map((r) => r.partial!)), 2)} | ${f(s.cost, 4)} | ${f(s.turns, 1)} | ${f(s.tools, 1)} | ${f(s.haya, 1)} |`);
    }
  }
  if (rows.some((r) => (r.tool_errors ?? 0) > 0)) {
    lines.push("", "## Tool errors by kind (total over all runs)", "", "| arm | errors | breakdown |", "| --- | ---: | --- |");
    for (const arm of arms) {
      const rs = rows.filter((r) => r.arm === arm);
      const kinds: Record<string, number> = {};
      for (const r of rs) for (const [k, v] of Object.entries(r.error_kinds ?? {})) kinds[k] = (kinds[k] ?? 0) + v;
      const total = rs.reduce((a, r) => a + (r.tool_errors ?? 0), 0);
      if (rs.length) lines.push(`| ${arm} | ${total} | ${Object.entries(kinds).sort((a, b) => b[1] - a[1]).map(([k, v]) => `${k} ${v}`).join(", ") || (total ? "not classified (older rows)" : "none")} |`);
    }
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
  lines.push("", "Accuracy is the strict ANSWER-line score. Containment is the old substring check on the whole answer (not available for blast tasks), kept for comparison with older runs; format failures are runs whose final ANSWER: line was missing or malformed.");
  lines.push("", "Tokens (all) = input + output + cache creation + cache read. Cost is `total_cost_usd` from the claude result.", "");

  lines.push("## Per task", "", `| task | tier | kind | ${arms.map((a) => `${a} correct`).join(" | ")} |`, `| --- | --- | --- | ${arms.map(() => "---:").join(" | ")} |`);
  for (const t of TASKS) {
    const cells = arms.map((a) => {
      const rs = rows.filter((r) => r.task === t.id && r.arm === a);
      return rs.length ? `${rs.filter((r) => r.correct).length}/${rs.length}` : "-";
    });
    lines.push(`| ${t.id} | ${t.tier} | ${t.kind} | ${cells.join(" | ")} |`);
  }

  const scored = rows.filter((r) => r.partial != null);
  if (scored.length) {
    const fmtOf = new Map(TASKS.map((t) => [t.id, t.format]));
    lines.push("", "## Partial credit", "",
      "Mean partial score of the strict ANSWER-line scorer (location: file, class and member of three; app-team and app-external: fields right of two; apps and blast: Jaccard of the app set; chain: longest common subsequence over the longer chain; count and value: 1 or 0).", "",
      "| arm | runs | mean partial | blast runs | blast exact |", "| --- | ---: | ---: | ---: | ---: |");
    for (const arm of arms) {
      const rs = scored.filter((r) => r.arm === arm);
      const bl = rs.filter((r) => fmtOf.get(r.task) === "blast");
      if (rs.length) lines.push(`| ${arm} | ${rs.length} | ${f(mean(rs.map((r) => r.partial!)), 2)} | ${bl.length} | ${bl.length ? pct(mean(bl.map((r) => (r.correct ? 1 : 0)))) : "-"} |`);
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
// SHA-256 of the composed prompts of the blast tasks as of the first blast runs: --validate fails if composePrompt drifts.
const BLAST_PROMPT_HASHES: Record<string, string> = {
  S17: "e0954ccd05b9cf56cc3c4ae5364cdce6313936a5d742096df135650f49f4eef8",
  S18: "9e2646edd7d07f5365ac4660afff5f75dac0368531dd1129093a1d7d9ab80a51",
  S19: "6761ed85323a076e7f99a6a57c2f71d51619d101685103e1b43a327f5a6041a0",
  S20: "391a52ed28ef299ee5dbe1e9ae5e7b3e17939f1f87e6276626f5135dbbcaa6e4",
  S21: "65fbfb0bd090432828d4a5901ae9b39a1a066eac3e7e208a4849114ae0658e16",
  S22: "94ce9e052ca06d092442c2a24eb0b0b548c1437ecd7d78595f94f07e2b69ac34",
  S23: "8e4e7bfc3e34569fd8b3f844711786495ec0eb42f7c9ead16f8a9750f9227cbd",
  S24: "44fee561f5ec2197f5aba91ac26826a4323b3ebe646dbaded719f175475338e0",
  S25: "114e22ed2535fd1a0bd2f3c333fb39c6068a8d6c3c218c2c6ee33f999aaf22a9",
  S26: "c3f819e6f254107cd0aef79e37b98a022f64033f607de79c10814d71063c8e70",
};
const sha256 = (s: string) => new Bun.CryptoHasher("sha256").update(s).digest("hex");

function validate(): number {
  const bad: string[] = [], notes: string[] = [];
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
  const word = (w: string) => new RegExp(`(?<![A-Za-z0-9_])${escapeRe(w)}(?![A-Za-z0-9_])`);
  const declares = (c: string, name: string) => new RegExp(`\\b(class|record|struct|interface|enum)\\s+${escapeRe(name)}\\b`).test(c);
  const perFormat: Record<string, number> = {};
  for (const t of ALL_TASKS) {
    perFormat[t.format] = (perFormat[t.format] ?? 0) + 1;
    const e = t.expect;
    if (!FORMATS[t.format]) { bad.push(`${t.id}: unknown format ${t.format}`); continue; }
    if (t.prompt.includes("ANSWER:")) bad.push(`${t.id}: prompt contains an ANSWER: instruction (composePrompt adds it)`);
    // the tiered task files are checked against the sample by arch-check.ts / code-check.ts; here only the shape of the expect
    if (t.format === "count") {
      if (!e || !Number.isInteger(e.count)) bad.push(`${t.id}: count task needs expect.count (an integer)`);
      continue;
    }
    if (t.format === "value") {
      if (!e || typeof e.value !== "string" || !e.value.trim()) bad.push(`${t.id}: value task needs expect.value (a non-empty string)`);
      if (e?.alt !== undefined && !(Array.isArray(e.alt) && e.alt.every((x: any) => typeof x === "string" && x.trim()))) bad.push(`${t.id}: expect.alt must be a list of non-empty strings`);
      continue;
    }
    if (TASK_SOURCE.get(t.id) !== "tasks.yaml") {
      if (!e || typeof e !== "object") bad.push(`${t.id}: missing expect`);
      continue;
    }
    switch (t.format) {
      case "location": {
        const row = t.fact ? factRow(t.fact) : undefined, system = t.fact ? systemOfFact(t.fact) : undefined;
        if (!row || !system) { bad.push(`${t.id}: fact ${t.fact} not found in any FACTS.md`); break; }
        if (e.file !== row.file) {
          // FACTS.md may list the call site; the answer is where the class is declared
          const f = join(SAMPLE, system, e.file);
          if (existsSync(f) && declares(readFileSync(f, "utf8"), e.class) && row.classMember.includes(e.class)) notes.push(`${t.id}: FACTS.md ${t.fact} lists ${row.file}, but ${e.class} is declared in ${e.file} (expect uses ${e.file})`);
          else bad.push(`${t.id}: expect.file ${e.file} differs from ${t.fact} file ${row.file}`);
        }
        if (!row.classMember.includes(e.class)) bad.push(`${t.id}: class ${e.class} not in ${t.fact} class.member ${row.classMember}`);
        for (const m of e.members) if (!row.classMember.includes(m)) bad.push(`${t.id}: member ${m} not in ${t.fact} class.member ${row.classMember}`);
        const file = join(SAMPLE, system, e.file);
        if (!existsSync(file)) { bad.push(`${t.id}: ${e.file} does not exist under ${system}`); break; }
        const text = readFileSync(file, "utf8");
        if (!declares(text, e.class)) bad.push(`${t.id}: class ${e.class} not declared in ${e.file}`);
        for (const m of e.members) if (!word(m).test(text)) bad.push(`${t.id}: member ${m} not in ${e.file}`);
        break;
      }
      case "app-team":
        if (!apps.has(e.app)) bad.push(`${t.id}: ${e.app} is not an app`);
        else if (org.owner.get(e.app) !== e.team) bad.push(`${t.id}: owner of ${e.app} is ${org.owner.get(e.app)}, not ${e.team}`);
        break;
      case "app-external":
        if (!apps.has(e.app)) bad.push(`${t.id}: ${e.app} is not an app`);
        else if (!org.externals.get(e.app)?.has(e.external)) bad.push(`${t.id}: ${e.app} has no external ${e.external} (has ${[...(org.externals.get(e.app) ?? [])]})`);
        break;
      case "apps": {
        for (const n of e.apps) if (!apps.has(n)) bad.push(`${t.id}: ${n} is not an app`);
        const d = t.derive;
        if (!d) { bad.push(`${t.id}: apps task without derive`); break; }
        let got: string[];
        switch (d.relation) {
          case "callers": got = callers(org, d.of); break;
          case "consumers": got = consumersOf(org, d.of); break;
          case "callers-outside-system": got = callers(org, d.of).filter((a) => systemOf(org, a) !== systemOf(org, d.of)); break;
          case "lifecycle": got = appsWithLifecycle(org, d.of); break;
          default: got = []; bad.push(`${t.id}: unknown relation ${d.relation}`);
        }
        if ([...got].sort().join() !== [...e.apps].sort().join()) bad.push(`${t.id}: expect.apps ${[...e.apps].sort()} differ from ${d.relation}(${d.of}) = ${got}`);
        break;
      }
      case "chain": {
        const files = (name: string, within?: string) => csText.filter(([p, c]) => declares(c, name) && (!within || dirname(p) === within));
        const start = files(e.chain[0])[0];
        if (!start) { bad.push(`${t.id}: type ${e.chain[0]} not declared`); break; }
        const dir = dirname(start[0]);
        for (const n of e.chain) if (!files(n, dir).length) bad.push(`${t.id}: type ${n} not declared in ${relative(SAMPLE, dir)}`);
        for (let i = 0; i + 1 < e.chain.length; i++) {
          const [a, b] = [e.chain[i], e.chain[i + 1]];
          // the next link is mentioned where the previous one is declared (or, for an interface, where the next one is)
          const ok = files(a, dir).some(([, c]) => word(b).test(c)) || files(b, dir).some(([, c]) => word(a).test(c));
          if (!ok) bad.push(`${t.id}: ${b} is not linked to ${a} in the sample code`);
        }
        break;
      }
      case "blast": {
        // independent recomputation of the blast radius from the describe files
        const set: string[] = e.apps ?? [], teams: string[] = e.teams ?? [];
        for (const n of [...set, t.root ?? ""]) if (!apps.has(n)) bad.push(`${t.id}: ${n} is not an app`);
        for (const o of teams) if (!owners.has(o)) bad.push(`${t.id}: ${o} is not a team`);
        if (e.counts?.apps !== set.length || e.counts?.teams !== teams.length) bad.push(`${t.id}: expect.counts disagree with the sets`);
        // independent computation (blast-check.ts): the reading is the subtype, the answer must differ for blast-events
        const mode = t.subtype === "blast-events";
        const got = blast(org, t.root!, { throughEvents: mode });
        if (got.apps.join() !== [...set].sort().join()) bad.push(`${t.id}: expect.apps ${[...set].sort()} differs from blast-check ${got.apps}`);
        if (got.teams.join() !== [...teams].sort().join()) bad.push(`${t.id}: expect.teams ${[...teams].sort()} differ from blast-check ${got.teams}`);
        if (mode && blast(org, t.root!, { throughEvents: false }).apps.join() === got.apps.join()) bad.push(`${t.id}: blast-events answer equals the dependency reading`);
        const want = BLAST_PROMPT_HASHES[t.id];
        if (!want) bad.push(`${t.id}: no frozen prompt hash`);
        else if (sha256(composePrompt(t)) !== want) bad.push(`${t.id}: composed prompt differs from the frozen one (hash mismatch)`);
        break;
      }
    }
  }
  const counts = ALL_TASKS.reduce((m, t) => ((m[t.kind] = (m[t.kind] ?? 0) + 1), m), {} as Record<string, number>);
  const perTier = ALL_TASKS.reduce((m, t) => ((m[t.tier] = (m[t.tier] ?? 0) + 1), m), {} as Record<string, number>);
  console.log(`tasks: ${JSON.stringify(counts)}; per tier: ${JSON.stringify(perTier)}; per format: ${JSON.stringify(perFormat)}`);
  // the task authors' own checks, when they exist
  for (const script of ["arch-check.ts", "code-check.ts"]) {
    const path = join(EVALS, script);
    if (!existsSync(path)) continue;
    const r = Bun.spawnSync(["bun", path, "--validate"], { cwd: ROOT });
    const out = (r.stdout.toString() + r.stderr.toString()).trim();
    if (out) console.log(`--- ${script} --validate\n${out}`);
    if (r.exitCode !== 0) bad.push(`${script} --validate exited ${r.exitCode}`);
  }
  for (const n of notes) console.log(`note: ${n}`);
  console.log(bad.length ? `PROBLEMS:\n${bad.join("\n")}` : "all expected values found; blast prompts match their frozen hashes");
  return bad.length ? 1 : 0;
}

// ------------------------------------------------------------------ selftest
function selftest(): number {
  let failed = 0, n = 0;
  const near = (a: number, b: number) => Math.abs(a - b) < 1e-9;
  // want: correct, partial (a number, or "mid" for 0 < partial < 1), format_ok
  const check = (id: string | Task, name: string, answer: string, correct: boolean, partial: number | "mid", formatOk = true) => {
    const t = typeof id === "string" ? ALL_TASKS.find((x) => x.id === id)! : id;
    id = t.id;
    const s = scoreTask(t, answer);
    const pOk = partial === "mid" ? s.partial > 0 && s.partial < 1 : near(s.partial, partial);
    const ok = s.correct === correct && pOk && s.format_ok === formatOk;
    n++;
    if (!ok) failed++;
    console.log(`${ok ? "ok  " : "FAIL"} ${id} ${name}: correct=${s.correct} partial=${s.partial.toFixed(2)} format_ok=${s.format_ok}`);
  };
  const prose = "Some prose first, mentioning FraudPolicy and CheckoutApi and Billing.\n\n";

  // location (L01)
  const L = (file: string, sym: string) => `ANSWER: file=${file} | symbol=${sym}`;
  const lf = "CheckoutApi/Domain.cs", ls = "FraudPolicy.NeedsScoring";
  check("L01", "correct", prose + L(lf, ls), true, 1);
  check("L01", "Ordering/ prefix", L("Ordering/" + lf, ls), true, 1);
  check("L01", "evals/sample-data/Ordering/ prefix", L("evals/sample-data/Ordering/" + lf, ls), true, 1);
  check("L01", "./ prefix", L("./evals/sample-data/Ordering/" + lf, ls), true, 1);
  check("L01", "backslashes", L("Ordering\\CheckoutApi\\Domain.cs", ls), true, 1);
  check("L01", ":28 suffix", L(lf + ":28", ls), true, 1);
  check("L01", ":26-30 suffix", L(lf + ":26-30", ls), true, 1);
  check("L01", "#L28 suffix", L(lf + "#L28", ls), true, 1);
  check("L01", "bare Domain.cs is wrong", L("Domain.cs", ls), false, 2 / 3);
  check("L01", "XCheckoutApi/Domain.cs is wrong", L("XCheckoutApi/Domain.cs", ls), false, 2 / 3);
  check("L01", "right file, wrong class", L(lf, "FraudCheckClient.Judge"), false, 1 / 3);
  check("L01", "right class, wrong file", L("OrderService/Domain.cs", ls), false, 2 / 3);
  check("L01", "member missing (bare class)", L(lf, "FraudPolicy"), true, 2 / 3);
  check("L01", "member not listed", L(lf, "FraudPolicy.Judge"), true, 2 / 3);
  check("L01", "Class::Member()", L(lf, "FraudPolicy::NeedsScoring()"), true, 1);
  check("L01", "Class.Member() in backticks", L(lf, "`FraudPolicy.NeedsScoring()`"), true, 1);
  check("L01", "case-insensitive", L(lf.toLowerCase(), "fraudpolicy.needsscoring"), true, 1);
  check("L01", "missing key", `ANSWER: file=${lf}`, false, 0, false);

  // app-team (S01)
  const AT = (app: string, team: string) => `ANSWER: app=${app} | team=${team}`;
  check("S01", "correct", prose + AT("FraudCheck", "Billing team"), true, 1);
  check("S01", "Billing vs Billing team", AT("FraudCheck", "Billing"), true, 1);
  check("S01", "app id alias", AT("app:billing_fraud_check", "Billing team"), true, 1);
  check("S01", "wrong team", AT("FraudCheck", "Ordering team"), false, 1 / 2);
  check("S01", "wrong app", AT("OrderService", "Billing team"), false, 1 / 2);
  check("S01", "swapped field values", AT("Billing team", "FraudCheck"), false, 0);
  check("S01", "missing key", "ANSWER: app=FraudCheck", false, 0, false);

  // app-external (S11)
  check("S11", "correct", "ANSWER: app=SmsGateway | external=Twilio", true, 1);
  check("S11", "wrong external", "ANSWER: app=SmsGateway | external=Stripe", false, 1 / 2);
  check("S11", "backticked, lower case", "`ANSWER: app=smsgateway | external=twilio`", true, 1);
  check("S11", "index ids", "ANSWER: app=app:notifications_sms_gateway | external=sys:twilio", true, 1);

  // count and value (synthetic tasks: the tiered files may not exist yet)
  const mk = (id: string, format: Format, expect: any): Task => ({ id, tier: "medium", kind: "system", target: "", prompt: "q", format, expect });
  const cnt = mk("C", "count", { count: 12 });
  const cnt0 = mk("cnt0", "count", { count: 0 });
  check(cnt, "count correct", prose + "ANSWER: count=12", true, 1);
  check(cnt, "count markdown and spaces", "**ANSWER: count= 12**", true, 1);
  check(cnt, "count backticks", "`ANSWER: count=12`", true, 1);
  check(cnt, "count last line wins", "ANSWER: count=3\nmore\nANSWER: count=12", true, 1);
  check(cnt, "count wrong", "ANSWER: count=11", false, 0);
  check(cnt, "count zero padded", "ANSWER: count=012", true, 1);
  check(cnt0, "count zero", "ANSWER: count=0", true, 1);
  check(cnt, "count decimal is a format failure", "ANSWER: count=12.0", false, 0, false);
  check(cnt, "count words is a format failure", "ANSWER: count=about 12", false, 0, false);
  check(cnt, "count thousands separator is a format failure", "ANSWER: count=1,200", false, 0, false);
  check(cnt, "count negative is a format failure", "ANSWER: count=-12", false, 0, false);
  check(cnt, "count empty", "ANSWER: count=", false, 0, false);
  check(cnt, "count missing line", "There are 12.", false, 0, false);
  check(cnt, "count wrong key", "ANSWER: apps=12", false, 0, false);
  const val = mk("V", "value", { value: "30s", alt: ["half a minute"] });
  const valNum = mk("valNum", "value", { value: "30" });
  const valMb = mk("valMb", "value", { value: "256 MB" });
  const valTxt = mk("valTxt", "value", { value: "Billing Team" });
  check(val, "value exact", prose + "ANSWER: value=30s", true, 1);
  check(val, "value 30 seconds", "ANSWER: value=30 seconds", true, 1);
  check(val, "value 30.0 secs", "ANSWER: value=30.0 secs", true, 1);
  check(val, "value quoted, bold", "ANSWER: value=**\"30 S\"**", true, 1);
  check(val, "value alt", "ANSWER: value=Half a  minute", true, 1);
  check(val, "value wrong number", "ANSWER: value=31s", false, 0);
  check(val, "value wrong unit", "ANSWER: value=30ms", false, 0);
  check(val, "value missing unit", "ANSWER: value=30", false, 0);
  check(val, "value 0.5 min is not assumed equal", "ANSWER: value=0.5 minutes", false, 0);
  check(valNum, "value plain number", "ANSWER: value=30.0", true, 1);
  check(valNum, "value unit where expect has none", "ANSWER: value=30s", false, 0);
  check(valMb, "value megabytes alias", "ANSWER: value=256 megabytes", true, 1);
  check(valMb, "value mb lower case, no space", "ANSWER: value=`256mb`", true, 1);
  check(valMb, "value gb is wrong", "ANSWER: value=256 GB", false, 0);
  check(valNum, "value count noun is ignored", "ANSWER: value=30 invoices", true, 1);
  check(valNum, "value count noun and a real unit differ", "ANSWER: value=30 minutes", false, 0);
  check(valNum, "value two-word count noun is ignored", "ANSWER: value=30 euro cents", true, 1);
  check(valNum, "value two-word phrase with a real unit differs", "ANSWER: value=30 whole minutes", false, 0);
  check(valMb, "value unit inside a phrase", "ANSWER: value=256 total megabytes", true, 1);
  check(valTxt, "value text case and spaces", "ANSWER: value=  billing   team ", true, 1);
  check(valTxt, "value text wrong", "ANSWER: value=Ordering team", false, 0);
  check(valTxt, "value text with a pipe is kept whole", "ANSWER: value=Billing team | extra", false, 0);
  check(val, "value empty", "ANSWER: value=", false, 0, false);
  check(val, "value missing line", "30s", false, 0, false);

  // apps (S05: OrderReadModel, EventCollector, InvoiceWorker, ShipmentApi; S16: ProductImporter, SupplierFeed)
  const A = (xs: string) => `ANSWER: apps=${xs}`;
  const s5 = "OrderReadModel, EventCollector, InvoiceWorker, ShipmentApi";
  check("S05", "correct", prose + A(s5), true, 1);
  check("S05", "other order and case", A("shipmentapi, InvoiceWorker, EventCollector, OrderReadModel"), true, 1);
  check("S05", "one extra", A(s5 + ", PickingApp"), false, 4 / 5);
  check("S05", "one missing", A("OrderReadModel, EventCollector, InvoiceWorker"), false, 3 / 4);
  check("S05", "none is wrong", A("none"), false, 0);
  check("S05", "lookalike name", A(s5.replace("InvoiceWorker", "InvoiceWorkerClient")), false, 3 / 5);
  check("S05", "duplicates", A(s5 + ", EventCollector"), true, 1);
  check("S05", "app id aliases", A("app:ordering_order_read_model, app:analytics_event_collector, app:billing_invoice_worker, app:shipping_shipment_api"), true, 1);
  check("S05", "missing key", "ANSWER: consumers=" + s5, false, 0, false);
  check("S16", "correct", A("ProductImporter, SupplierFeed"), true, 1);
  check("S16", "none is wrong", A("none"), false, 0);
  check("S16", "one extra", A("ProductImporter, SupplierFeed, PricingService"), false, 2 / 3);

  // chain (S13)
  const C = (xs: string) => `ANSWER: chain=${xs}`;
  const c13 = "CheckoutApi > CheckoutHandler > IPaymentPort > PaymentsApiClient";
  check("S13", "correct", prose + C(c13), true, 1);
  check("S13", "arrows", C("CheckoutApi → CheckoutHandler → IPaymentPort → PaymentsApiClient"), true, 1);
  check("S13", "-> separators", C("CheckoutApi -> CheckoutHandler -> IPaymentPort -> PaymentsApiClient"), true, 1);
  check("S13", "backticked names", C("`CheckoutApi` > `CheckoutHandler` > `IPaymentPort` > `PaymentsApiClient`"), true, 1);
  check("S13", "order swap", C("CheckoutApi > IPaymentPort > CheckoutHandler > PaymentsApiClient"), false, 3 / 4);
  check("S13", "intermediate missing", C("CheckoutApi > CheckoutHandler > PaymentsApiClient"), false, 3 / 4);
  check("S13", "ends omitted", C("CheckoutHandler > IPaymentPort"), false, 2 / 4);
  check("S13", "wrong name", C("CheckoutApi > CheckoutHandler > IPaymentPort > PaymentsApi"), false, 3 / 4);

  // every format: malformed line, no line, last line wins, bold or backticked line
  const good: [string, string, string][] = [
    ["L01", L(lf, ls), "ANSWER: nothing useful"],
    ["S01", AT("FraudCheck", "Billing team"), "ANSWER: FraudCheck, Billing"],
    ["S11", "ANSWER: app=SmsGateway | external=Twilio", "ANSWER: SmsGateway"],
    ["S05", A(s5), "ANSWER: lots of apps"],
    ["S13", C(c13), "ANSWER: a few classes"],
  ];
  for (const [id, line, bogus] of good) {
    check(id, "malformed line", `${prose}${bogus}`, false, 0, false);
    check(id, "no line", prose + "I think it is this one.", false, 0, false);
    check(id, "last ANSWER line wins", `${bogus}\n${prose}${line}`, true, 1);
    check(id, "first line wrong, last right", `${line.replace(/=[^|]*/, "=Nope")}\n${line}`, true, 1);
    check(id, "bold line", `${prose}**${line}**`, true, 1);
    check(id, "backticked line", `${prose}\`${line}\``, true, 1);
    check(id, "last line malformed", `${line}\n${bogus}`, false, 0, false);
  }

  // blast (S17): the exact scorer, unchanged
  const t = ALL_TASKS.find((x) => x.id === "S17")!;
  const line = "ANSWER: apps=PaymentGateway, RefundService, InvoiceWorker, PaymentsApi, ReturnsApi, CheckoutApi, WebShop, MobileBff | teams=Billing team, Ordering team, Storefront team | counts=8,3";
  const bprose = "If LedgerService goes down, 8 applications and 3 teams are affected. LedgerDb is also absent, so I did not count it, and OrderService only reads from the same queue.\n\n";
  const cases: [string, string, boolean][] = [
    ["correct", `${bprose}${line}`, true],
    ["correct, markdown around the line and lower case names", `${bprose}**${line.toLowerCase().replace("answer", "ANSWER")}**`, true],
    ["extra app in the line", `${bprose}${line.replace("MobileBff |", "MobileBff, LedgerDb |").replace("counts=8,3", "counts=9,3")}`, false],
    ["extra app mentioned only in prose", `${bprose}OrderService and EventCollector are not affected.\n${line}`, true],
    ["root listed in the line", `${bprose}${line.replace("MobileBff |", "MobileBff, LedgerService |").replace("counts=8,3", "counts=9,3")}`, false],
    ["missing app", `${bprose}${line.replace(" MobileBff", "").replace("counts=8,3", "counts=7,3")}`, false],
    ["missing line", bprose + "Apps: PaymentGateway, RefundService, InvoiceWorker, PaymentsApi, ReturnsApi, CheckoutApi, WebShop, MobileBff.", false],
    ["malformed line", `${bprose}ANSWER: 8 apps, 3 teams`, false],
    ["counts disagree with the list", `${bprose}${line.replace("counts=8,3", "counts=7,3")}`, false],
    ["counts disagree with the expected", `${bprose}${line.replace("PaymentsApi, ", "").replace("counts=8,3", "counts=7,3")}`, false],
    ["wrong team", `${bprose}${line.replace("Storefront team", "Shipping team")}`, false],
    ["lookalike name", `${bprose}${line.replace("PaymentsApi,", "PaymentsApiClient,")}`, false],
    ["last ANSWER line wins", `ANSWER: apps=X | teams=Y | counts=1,1\n${bprose}${line}`, true],
  ];
  for (const [name, answer, want] of cases) {
    const s = scoreExact(t, answer);
    const ok = s.correct === want;
    n++;
    if (!ok) failed++;
    console.log(`${ok ? "ok  " : "FAIL"} S17 ${name}: correct=${s.correct} partial=${s.partial.toFixed(2)}`);
  }
  check("S17", "missing line: format_ok false, partial 0", "no line", false, 0, false);
  check("S17", "via scoreTask: correct", line, true, 1);
  // the heuristic for old answers: list items under the "affected" heading, nothing from the teams section or the prose
  const old = `**LedgerService down: 8 applications and 3 teams affected**\n\nAffected applications:\n- PaymentGateway — calls LedgerService\n- RefundService\n- InvoiceWorker\n- PaymentsApi\n- ReturnsApi\n- CheckoutApi\n- WebShop\n- MobileBff\n\nTeams:\n- Billing team (PaymentGateway)\n- Ordering team\n- Storefront team\n\nOrderService is not affected.`;
  const h = scoreExactHeuristic(t, old);
  const hok = h.correct && h.heuristic === true;
  n++;
  if (!hok) failed++;
  console.log(`${hok ? "ok  " : "FAIL"} S17 heuristic on an old list answer: correct=${h.correct}`);
  // preview heuristics for old prose answers (no ANSWER: line): one hand-written answer per format
  const pv = (id: string, name: string, answer: string, want: boolean) => {
    const t = ALL_TASKS.find((x) => x.id === id)!;
    const p = preview(t, { answer, is_error: false });
    const ok = p.correct === want;
    n++;
    if (!ok) failed++;
    console.log(`${ok ? "ok  " : "FAIL"} ${id} preview ${name}: correct=${p.correct} partial=${p.partial.toFixed(2)} (line: ${previewLine(t, answer)})`);
  };
  pv("L01", "leads with the answer", "The cut-off is `FraudPolicy.SkipScoringBelowCents` in `Ordering/CheckoutApi/Domain.cs:28`. It defaults to 1500.\n\n`CheckoutHandler.Run` in `Handler.cs:10` calls it.", true);
  pv("L01", "wrong file named first", "The check is `OrderTransitions.IsAllowed` in `Ordering/OrderService/Policies.cs`.\n\nSee also `Ordering/CheckoutApi/Domain.cs` (FraudPolicy).", false);
  pv("S01", "app and team in prose", "**FraudCheck** scores orders for fraud risk. It is owned by the Billing team.", true);
  pv("S01", "wrong team", "FraudCheck scores orders. It is owned by the Ordering team.", false);
  pv("S05", "list under the heading", "Apps affected by a format change of OrderEvents:\n- OrderReadModel\n- EventCollector\n- InvoiceWorker\n- ShipmentApi\n\nOrderService produces to the topic.", true);
  pv("S03", "app named in the question is dropped", "CheckoutApi calls PaymentsApi through PaymentsApiClient.", true);
  pv("S16", "none answer", "None of the apps in the shop are marked as deprecated.", false);
  pv("S16", "list answer", "Two apps are deprecated:\n- ProductImporter\n- SupplierFeed", true);
  pv("S13", "arrow line", "CheckoutApi reaches PaymentsApiClient through two classes.\n\nThe chain is CheckoutApi \u2192 CheckoutHandler \u2192 IPaymentPort \u2192 PaymentsApiClient.", true);
  pv("S13", "start omitted", "Chain: CheckoutHandler > IPaymentPort > PaymentsApiClient", true);
  pv("S13", "wrong order", "CheckoutApi -> IPaymentPort -> CheckoutHandler -> PaymentsApiClient", false);
  pv("S11", "app-external", "SmsGateway sends the messages and hands them to Twilio.", true);
  // tool-call counting: a hand-written stream-json fragment through the same counter runOne uses
  {
    const stream = [
      { type: "assistant", message: { content: [{ type: "tool_use", id: "1", name: "mcp__haya__find", input: { terms: "billing" } }, { type: "text", text: "x" }] } },
      { type: "assistant", message: { content: [{ type: "tool_use", id: "2", name: "mcp__haya__impact", input: { name: "OrderService" } }] } },
      { type: "assistant", message: { content: [{ type: "tool_use", id: "3", name: "Read", input: { file_path: "a.cs" } }] } },
      { type: "assistant", message: { content: [{ type: "tool_use", id: "4", name: "Bash", input: { command: "haya app show X" } }] } },
      { type: "assistant", message: { content: [{ type: "tool_use", id: "5", name: "mcp__other__find", input: {} }] } },
    ].map((m) => JSON.stringify(m)).join("\n");
    const c: Counters = { tool_calls: 0, tools: {}, haya_calls: 0 };
    for (const line of stream.split("\n")) for (const b of JSON.parse(line).message.content) if (b.type === "tool_use") countToolUse(c, b);
    const ck = (name: string, ok: boolean) => { n++; if (!ok) failed++; console.log(`${ok ? "ok  " : "FAIL"} counters ${name}: ${JSON.stringify(c)}`); };
    ck("tool_calls", c.tool_calls === 5);
    ck("mcp_calls counts only mcp__haya__*", c.mcp_calls === 2);
    ck("errorKind ambiguous", errorKind("Ambiguous: 'A/B' matches 2. Repeat with name and entity") === "ambiguous");
    ck("errorKind not-found", errorKind("No app 'x'.\nDid you mean:") === "not-found");
    ck("errorKind server-down", errorKind("Connection closed") === "server-down");
    ck("errorKind other", errorKind("boom") === "other" && resultText([{ type: "text", text: "Ambiguous" }]) === "Ambiguous");
    ck("haya_calls = mcp + Bash haya", c.haya_calls === 3);
    ck("per-tool names", c.tools["mcp__haya__find"] === 1 && c.tools["Read"] === 1);
    const d: Counters = { tool_calls: 0, tools: {}, haya_calls: 0 };
    countToolUse(d, { name: "Read", input: {} });
    ck("cli-style row has no mcp_calls", d.mcp_calls === undefined && d.haya_calls === 0);
  }
  console.log(failed ? `${failed} of ${n} case(s) FAILED` : `all ${n} cases ok`);
  return failed ? 1 : 0;
}

// ------------------------------------------------------------------ preview of old prose answers
// Old answers (before the ANSWER: line) were judged by containment. The preview reads each one roughly the way the strict scorer
// would and scores that reading with the real scorer, so the flips against the old verdict can be hand-checked. It is a preview
// to find flips, never a headline number. Answers lead with the answer and discuss alternatives later, so every rule takes the
// FIRST mention (in the first paragraph where that makes sense), not the last.
let typeIndex: Map<string, Set<string>> | undefined;
// every type declared in the sample code: name -> relative paths of the files declaring it
function sampleTypes(): Map<string, Set<string>> {
  if (typeIndex) return typeIndex;
  typeIndex = new Map();
  const walk = (d: string) => {
    for (const n of readdirSync(d)) {
      if (EXCLUDE.has(n)) continue;
      const p = join(d, n);
      if (statSync(p).isDirectory()) { walk(p); continue; }
      if (!n.endsWith(".cs")) continue;
      for (const m of readFileSync(p, "utf8").matchAll(/\b(?:class|record|struct|interface|enum)\s+([A-Za-z_]\w*)/g)) {
        const set = typeIndex!.get(m[1]) ?? new Set<string>();
        set.add(relative(SAMPLE, p).replaceAll("\\", "/"));
        typeIndex!.set(m[1], set);
      }
    }
  };
  walk(SAMPLE);
  return typeIndex;
}
const firstParagraph = (answer: string) => answer.trim().split(/\n\s*\n/)[0] ?? "";
const PATH_RE = /[\w./\\-]+\.(?:cs|ts|js|sql)\b/;
// the term that occurs earliest in text (word boundaries, case-insensitive), or undefined
function earliest(text: string, terms: Iterable<string>): string | undefined {
  let best: string | undefined, at = Infinity;
  for (const t of terms) {
    const m = new RegExp(`(?<![A-Za-z0-9_])${escapeRe(t)}(?![A-Za-z0-9_])`, "i").exec(text);
    if (m && m.index < at) { at = m.index; best = t; }
  }
  return best;
}
// The ANSWER: line a careful reader would write from the prose, or null when it cannot be read off.
// location: first file path of the first paragraph (else of the answer); class = first sample type named in the first paragraph
//   (else the answer) that is declared in that file, else the first sample type named; `Class.Member` kept when written so.
// app-team / app-external: first app name of the first paragraph (else the answer); first team / external anywhere.
// apps: heuristicApps over the app vocabulary, minus apps the question names (unless expected); none/no apps -> empty.
// chain: the first line with an arrow and two or more sample types, else the first paragraph; sample types in order of first
//   mention; the chain start is prepended when missing.
function previewLine(task: Task, answer: string): string | null {
  const para = firstParagraph(answer);
  switch (task.format) {
    case "location": {
      const path = PATH_RE.exec(para)?.[0] ?? PATH_RE.exec(answer)?.[0];
      if (!path) return null;
      const types = sampleTypes();
      const scope = PATH_RE.test(para) ? para : answer;
      const rel = pathKey(path);
      const text = scope.replace(new RegExp(PATH_RE.source, "g"), " ");
      const cands = [...text.matchAll(/(?<![A-Za-z0-9_.])([A-Za-z_]\w*)(?:\.([A-Za-z_]\w*))?/g)].filter((m) => types.has(m[1]));
      const declaredHere = (n: string) => [...(types.get(n) ?? [])].some((f) => pathOk(f.toLowerCase(), rel) || pathOk(rel, f.toLowerCase()));
      const pick = cands.find((m) => declaredHere(m[1])) ?? cands[0];
      if (!pick) return null;
      return `ANSWER: file=${path} | symbol=${pick[1]}${pick[2] ? "." + pick[2] : ""}`;
    }
    case "app-team": {
      const app = earliest(para, APPS()) ?? earliest(answer, APPS());
      const team = earliest(answer, new Set(ORG().owner.values()));
      return `ANSWER: app=${app ?? "?"} | team=${team ?? "?"}`;
    }
    case "app-external": {
      const app = earliest(para, APPS()) ?? earliest(answer, APPS());
      const ext = earliest(answer, new Set([...ORG().externals.values()].flatMap((s) => [...s])));
      return `ANSWER: app=${app ?? "?"} | external=${ext ?? "?"}`;
    }
    case "apps": {
      if (/^\W*(?:none\b|no apps?\b|no [\w ]{0,40}\b(?:are|is|exist|found|marked)\b)/i.test(para)) return "ANSWER: apps=none";
      const exp = new Set<string>(task.expect.apps.map((e: string) => e.toLowerCase()));
      const named = new Set(APPS().filter((n) => mentionsApp(task.prompt, n) && !exp.has(n.toLowerCase())).map((n) => n.toLowerCase()));
      const got = [...heuristicApps(answer, APPS(), true)].filter((n) => !named.has(n));
      return `ANSWER: apps=${got.length ? got.join(", ") : "none"}`;
    }
    case "chain": {
      const types = sampleTypes();
      const namesIn = (text: string) => {
        const seen: string[] = [];
        for (const m of text.replace(/[\w./\\-]+\.(?:cs|ts|js|sql)\b/g, " ").matchAll(/[A-Z]\w*/g)) if (types.has(m[0]) && !seen.includes(m[0])) seen.push(m[0]);
        return seen;
      };
      // on an arrow line only the names next to the arrows count (the line may also say "X implements Y ...")
      const ARROW = /\s*(?:\u2192|->|(?<!-)>)\s*/;
      const fromArrows = (l: string) => {
        const parts = l.split(ARROW).map(namesIn);
        const out: string[] = [];
        parts.forEach((ns, i) => { const n = i === 0 ? ns[ns.length - 1] : ns[0]; if (n && out[out.length - 1] !== n) out.push(n); });
        return out;
      };
      const arrowLine = answer.split("\n").find((l) => ARROW.test(l) && fromArrows(l).length >= 2);
      const chain = arrowLine ? fromArrows(arrowLine) : namesIn(para);
      const start: string = task.expect.chain[0];
      if (chain[0]?.toLowerCase() !== start.toLowerCase()) chain.unshift(start);
      return `ANSWER: chain=${chain.join(" > ")}`;
    }
    default: return null;
  }
}
function preview(task: Task, row: { answer: string; is_error: boolean }): { correct: boolean; partial: number } {
  const line = previewLine(task, row.answer);
  if (!line) return { correct: false, partial: 0 };
  const s = scoreTask(task, line);
  return { correct: !row.is_error && s.correct, partial: s.partial };
}

// ------------------------------------------------------------------ rescore
// Rescore an existing run (see --help). Writes results.jsonl, summary.md and flips.tsv into --out (else in place).
function rescore(dir: string): number {
  const src = resolve(dir);
  const rows: Row[] = readFileSync(join(src, "results.jsonl"), "utf8").split("\n").filter((l) => l.trim()).map((l) => JSON.parse(l));
  const byId = new Map(ALL_TASKS.map((t) => [t.id, t]));
  const rate = (rs: Row[], g: (r: Row) => boolean | undefined) => (rs.length ? rs.filter((r) => g(r)).length / rs.length : NaN);
  const isBlast = (r: Row) => byId.get(r.task)?.format === "blast";
  const before = rows.map((r) => ({ ...r }));
  const flips: { r: Row; oldCorrect: boolean }[] = [];
  let containmentMismatch = 0;
  const mismatches: string[] = [];
  for (const r of rows) {
    const t = byId.get(r.task);
    if (!t) throw new Error(`Unknown task ${r.task} in ${src}`);
    r.tier = t.tier; // rows from before `tier` are easy
    const oldCorrect = r.correct, wasStrict = r.scoring === "strict";
    const cc = containment(t, r.answer);
    if (r.jaccard !== undefined) { if (r.partial == null) r.partial = r.jaccard; delete r.jaccard; }
    delete r.rescored_heuristic;
    const got = parseAnswer(r.answer, t.format);
    if (got) {
      const sc = scoreTask(t, r.answer);
      r.correct = !r.is_error && sc.correct; r.partial = sc.partial; r.format_ok = true; r.scoring = "strict"; r.correct_containment = cc;
      delete r.preview_correct; delete r.preview_partial; delete r.preview_line;
    } else if (wasStrict) { // a run with the ANSWER: line prompt that did not produce a valid line: a real format failure
      r.correct = false; r.partial = 0; r.format_ok = false; r.correct_containment = cc;
      delete r.preview_correct; delete r.preview_partial; delete r.preview_line;
    } else if (t.format === "blast") {
      const sc = scoreExactHeuristic(t, r.answer);
      r.correct = !r.is_error && sc.correct; r.partial = sc.partial; r.format_ok = false; r.scoring = "heuristic"; r.correct_containment = null;
      r.preview_correct = r.correct; r.preview_partial = sc.partial;
    } else {
      r.scoring = "legacy"; delete (r as any).format_ok; r.correct_containment = cc; // r.correct stays the old containment verdict
      if (!r.is_error && cc !== oldCorrect) { containmentMismatch++; mismatches.push(`${r.task} ${r.arm} #${r.repeat}: old ${oldCorrect}, recomputed ${cc}`); }
      const p = preview(t, r);
      r.preview_correct = p.correct; r.preview_partial = p.partial; r.preview_line = previewLine(t, r.answer);
      if (oldCorrect !== p.correct) flips.push({ r, oldCorrect });
    }
  }
  const out = resolve(String(args.out ?? src));
  mkdirSync(out, { recursive: true });
  writeFileSync(join(out, "results.jsonl"), rows.map((x) => JSON.stringify(x)).join("\n") + "\n");
  const esc = (s: string) => s.replaceAll("\\", "\\\\").replaceAll("\t", "\\t").replaceAll("\r", "").replaceAll("\n", "\\n");
  writeFileSync(join(out, "flips.tsv"), ["task\tformat\tarm\trepeat\told_correct\tpreview_correct\tpreview_partial\tanswer_tail",
    ...flips.map(({ r, oldCorrect }) => [r.task, byId.get(r.task)!.format, r.arm, r.repeat, oldCorrect, r.preview_correct, (r.preview_partial ?? 0).toFixed(2), esc(r.answer.slice(-300))].join("\t"))].join("\n") + "\n");
  const arms = ["bare", "baseline", "cli", "mcp", "cli-hybrid", "cli-routed", "cli-routed-sem", "static", "codegraph"].filter((a) => rows.some((r) => r.arm === a));
  const kinds = { strict: 0, heuristic: 0, legacy: 0 } as Record<string, number>;
  for (const r of rows) kinds[r.scoring]++;
  const ctx: Ctx = {
    model: rows[0]?.model ?? MODEL, repeats: Math.max(1, ...rows.map((r) => r.repeat)), arms,
    tasks: ALL_TASKS.filter((t) => rows.some((r) => r.task === t.id)),
    note: `Rescored from \`${src}\`: ${kinds.strict} strict (ANSWER: line), ${kinds.heuristic} heuristic (blast, no ANSWER: line), ${kinds.legacy} legacy (containment verdict kept, preview strict reading added; ${flips.length} flip(s), see flips.tsv).`,
  };
  writeFileSync(join(out, "summary.md"), summarise(rows, ctx));
  console.log(`rescored ${rows.length} row(s): ${kinds.strict} strict, ${kinds.heuristic} heuristic, ${kinds.legacy} legacy -> ${out}`);
  console.log("blast exact per arm (before -> after):");
  for (const arm of arms) {
    const b = before.filter((r) => r.arm === arm && isBlast(r)), a = rows.filter((r) => r.arm === arm && isBlast(r));
    if (a.length) console.log(`  ${arm}: ${pct(rate(b, (r) => r.correct))} (${b.filter((r) => r.correct).length}/${b.length}) -> ${pct(rate(a, (r) => r.correct))} (${a.filter((r) => r.correct).length}/${a.length})`);
  }
  console.log("legacy rows per arm: containment accuracy vs preview strict, flips:");
  for (const arm of arms) {
    const l = rows.filter((r) => r.arm === arm && r.scoring === "legacy");
    if (!l.length) continue;
    const pf = l.filter((r) => r.correct && !r.preview_correct).length, fp = l.filter((r) => !r.correct && r.preview_correct).length;
    console.log(`  ${arm}: ${l.length} rows, containment ${pct(rate(l, (r) => r.correct))} (${l.filter((r) => r.correct).length}) vs preview ${pct(rate(l, (r) => r.preview_correct))} (${l.filter((r) => r.preview_correct).length}); flips pass->fail ${pf}, fail->pass ${fp}`);
  }
  console.log(`containment recompute mismatches (legacy, !is_error): ${containmentMismatch}`);
  for (const m of mismatches.slice(0, 10)) console.log(`  ${m}`);
  console.log(`flips total: ${flips.length}`);
  return 0;
}

// ------------------------------------------------------------------ main
async function main() {
  console.log(`# ${TASKS.length} task(s) x ${ARMS.length} arm(s) x ${REPEATS} repeat(s) = ${TASKS.length * ARMS.length * REPEATS} runs, model ${MODEL}`);
  console.log(`# out ${OUT}`);
  if (DRY) {
    if (ARMS.includes("mcp") && !ARMS.includes("cli")) {
      console.log(`\n# once: haya wrapper ${join(BIN, "haya")} -> dotnet ${TOOL_DLL} "$@"`);
      console.log(`# once: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "cache", "build", "--cache", INDEX_DIR, "<50 app .sln files>"])})  # then strip the absolute path from index.json`);
    }
    if (ARMS.includes("mcp")) console.log(`# once: ${MCP_CONFIG} = ${JSON.stringify({ mcpServers: { haya: { command: join(BIN, "haya-mcp"), args: [] } } })}  # haya-mcp: logs start + stderr to ${MCP_LOG}, then exec haya mcp`);
    if (ARMS.includes("cli")) {
      console.log(`\n# once: haya wrapper ${join(BIN, "haya")} -> dotnet ${TOOL_DLL} "$@"`);
      console.log(`# once: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "cache", "build", "--cache", INDEX_DIR, "<50 app .sln files>"])})  # then strip the absolute path from index.json`);
    }
    if (ARMS.includes("cli-hybrid")) {
      console.log(`\n# once: haya wrapper ${join(BIN_HYBRID, "haya")} -> FERRET_OFFLINE=1 dotnet ${TOOL_DLL} "$@"`);
      console.log(`# once: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "index", "--search", "hybrid", "--index", INDEX_HYBRID_DIR, "<50 app .sln files>"])})  # downloads the semantic model once into the per-user cache; then strip the absolute path from index.json`);
    }
    if (ARMS.includes("cli-routed") || ARMS.includes("cli-routed-sem")) {
      if (!ARMS.includes("cli")) {
        console.log(`\n# once: haya wrapper ${join(BIN, "haya")} -> dotnet ${TOOL_DLL} "$@"`);
        console.log(`# once: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "cache", "build", "--cache", INDEX_DIR, "<50 app .sln files>"])})  # then strip the absolute path from index.json`);
      }
    }
    if (ARMS.includes("cli-routed-sem")) {
      console.log(`\n# once: check ${join(FERRET_MODEL_DIR, "model_quantized.onnx")} exists and \`ferret --version\` runs`);
      console.log(`# per run, before claude starts (untimed): FERRET_CACHE_DIR=<fresh mkdtemp haya-eval-ferret-cache-*> FERRET_MODEL_DIR=${FERRET_MODEL_DIR} FERRET_OFFLINE=1 (cd <workdir> && ferret --index --sem .); cache dir removed with the work dir`);
    }
    if (ARMS.includes("codegraph")) {
      console.log(`\n# once: codegraph wrapper ${join(BIN, "codegraph")} -> ${CODEGRAPH_BIN} "$@" (CODEGRAPH_TELEMETRY=0 DO_NOT_TRACK=1)`);
      console.log(`# once: filtered copy of sample-data -> ${CG_SRC}; (cd there && ${CODEGRAPH_BIN} init .); keep .codegraph/ as ${CG_INDEX}`);
    }
    if (ARMS.includes("static")) console.log(`# once, per system dir: (cd ${SAMPLE} && ${show(["dotnet", TOOL_DLL, "describe", "-d", "members", "-f", "yaml", "-o", join(ARCH_DIR, "<system>.yaml"), "<system>/<App>/<App>.sln ..."])})`);
    for (const t of TASKS) for (const arm of ARMS) for (let r = 1; r <= REPEATS; r++) {
      console.log(`\n# ${t.id} ${t.kind} arm=${arm} repeat=${r}`);
      console.log(`#   work dir: copy of evals/sample-data without ${[...EXCLUDE].join(", ")}; CLAUDE.md from evals/arms/${arm}` +
        (arm === "bare" ? "; every Haya attribute and using stripped from the .cs files" : arm === "cli" || arm === "cli-routed" ? "; cache read from outside the work dir (wrapper sets HAYA_CACHE__PATH); PATH has the haya wrapper" : arm === "mcp" ? "; cache read from outside the work dir (HAYA_CACHE__PATH); no Bash tool; `haya mcp` server (cwd = work dir) from --mcp-config" : arm === "cli-routed-sem" ? "; cache read from outside the work dir (wrapper sets HAYA_CACHE__PATH); PATH has the haya wrapper; ferret index prebuilt in a per-run FERRET_CACHE_DIR (FERRET_MODEL_DIR, FERRET_OFFLINE=1)" : arm === "cli-hybrid" ? "; .haya/index from the cached hybrid index; PATH has the offline haya wrapper" : arm === "static" ? "; architecture/ from the cached describe files" : arm === "codegraph" ? "; .codegraph/ from the cached index; PATH has the codegraph wrapper" : ""));
      console.log(`(cd <workdir> && CLAUDE_CODE_DISABLE_AUTO_MEMORY=1${arm === "cli" || arm === "codegraph" || arm === "cli-routed" ? ` PATH=${BIN}:$PATH` : arm === "cli-routed-sem" ? ` PATH=${BIN}:$PATH FERRET_CACHE_DIR=<ferret cache> FERRET_MODEL_DIR=${FERRET_MODEL_DIR} FERRET_OFFLINE=1` : arm === "cli-hybrid" ? ` PATH=${BIN_HYBRID}:$PATH` : ""} ${show(claudeArgv(t, arm))})`);
    }
    return;
  }
  mkdirSync(OUT, { recursive: true });
  if (ARMS.includes("cli") || ARMS.includes("mcp") || ARMS.includes("cli-routed") || ARMS.includes("cli-routed-sem")) { ensureWrapper(); ensureIndex(); }
  if (ARMS.includes("mcp")) ensureMcpConfig();
  if (ARMS.includes("cli-routed-sem")) ensureFerret();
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
