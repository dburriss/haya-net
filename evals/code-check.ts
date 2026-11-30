#!/usr/bin/env bun
// Independent check of the code-level tasks (tasks-code-medium.yaml, tasks-code-hard.yaml) against the sample code.
//
// No dependencies, no Haya code: it reads the files under evals/sample-data (regex over the C# and JSON text) and
// recomputes each task's answer from them, including the architecture step (owner, kind, lifecycle, tier, who calls whom),
// read from the [assembly: Meta] and [Collaborator] attributes as text.
//
//   bun evals/code-check.ts --validate        every expect is true in the code; the architecture is untouched; exit 1 otherwise
//   bun evals/code-check.ts --validate --arch also run evals/sample-data/check.ts (describe vs examples/org-explorer; needs a built Haya.Tool)
//   bun evals/code-check.ts --answers         print the recomputed answer of every task

import { existsSync, readdirSync, readFileSync, statSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import { spawnSync } from "node:child_process";

const evalsDir = import.meta.dir;
const repoRoot = resolve(evalsDir, "..");
const sampleDir = join(evalsDir, "sample-data");
const TASK_FILES = ["tasks-code-medium.yaml", "tasks-code-hard.yaml"];

// ------------------------------------------------------------------ helpers
const read = (p: string) => readFileSync(join(sampleDir, p), "utf8");
const exists = (p: string) => existsSync(join(sampleDir, p));
const lineOf = (p: string, needle: string) => read(p).split("\n").findIndex((l) => l.includes(needle)) + 1;

/** Captured group of the first match of `re` in the file, or throws. */
function cap(file: string, re: RegExp): string {
  const m = re.exec(read(file));
  if (!m) throw new Error(`${file}: no match for ${re}`);
  return m[1];
}
const num = (file: string, re: RegExp) => Number(cap(file, re).replace(/_/g, ""));

const systems = readdirSync(sampleDir).filter((d) => statSync(join(sampleDir, d)).isDirectory() && exists(`${d}/${d}.sln`));
const appDirs: { system: string; app: string }[] = [];
for (const system of systems)
  for (const app of readdirSync(join(sampleDir, system)))
    if (exists(`${system}/${app}/${app}.sln`)) appDirs.push({ system, app });
const systemOf = (app: string) => appDirs.find((a) => a.app === app)?.system ?? (() => { throw new Error(`unknown app ${app}`); })();
const appFile = (app: string) => `${systemOf(app)}/${app}/${app}.cs`;
const csFiles = (app: string) =>
  readdirSync(join(sampleDir, systemOf(app), app)).filter((f) => f.endsWith(".cs")).map((f) => `${systemOf(app)}/${app}/${f}`);

interface Meta { app: string; system: string; owner: string; kind: string; lifecycle: string; tier: string; description: string; collaborators: string[] }
const metaCache = new Map<string, Meta>();
function meta(app: string): Meta {
  const hit = metaCache.get(app);
  if (hit) return hit;
  const text = read(appFile(app));
  const block = /\[assembly:\s*Meta\(([\s\S]*?)\)\]/.exec(text)?.[1] ?? "";
  const str = (k: string) => new RegExp(`${k}\\s*=\\s*"([^"]*)"`).exec(block)?.[1] ?? "";
  const kind = /Kind\s*=\s*AppKind\.(\w+)/.exec(block)?.[1] ?? "";
  const collaborators = [...text.matchAll(/\[Collaborator\(([\s\S]*?)\)\]/g)].map((m) => /AppName\s*=\s*"([^"]*)"/.exec(m[1])?.[1] ?? "");
  const m = { app, system: systemOf(app), owner: str("Owner"), kind, lifecycle: str("Lifecycle"), tier: str("Tier"), description: str("Description"), collaborators };
  metaCache.set(app, m);
  return m;
}
const allMeta = () => appDirs.map((a) => meta(a.app));
const only = <T>(xs: T[], what: string): T => {
  if (xs.length !== 1) throw new Error(`${what}: expected exactly one, got ${xs.length}`);
  return xs[0];
};

/** Files of the app (other than `except`) that mention the symbol: 0 means it is dead code. */
function usedOutside(app: string, symbol: string, except: string): number {
  return csFiles(app).filter((f) => !f.endsWith(`/${except}`) && new RegExp(`\\b${symbol}\\b`).test(read(f))).length;
}

/** Effective config value: appsettings.json overlaid by appsettings.Production.json (objects merge, arrays and scalars replace). */
function effective(app: string, path: string): unknown {
  const dir = `${systemOf(app)}/${app}`;
  const pick = (file: string) => {
    let cur: any = JSON.parse(read(`${dir}/${file}`));
    for (const p of path.split(".")) cur = cur?.[p];
    return cur;
  };
  return pick("appsettings.Production.json") ?? pick("appsettings.json");
}

// ------------------------------------------------------------------ the answers, recomputed from the code
// Each entry returns the answer: a number (count), a string/number (value), string[] (apps), {app,team}, or
// { file, class, members } for location (the task's expect is then compared with it).
type Answer = number | string | string[] | { app: string; team: string } | { file: string; class: string; members: string[] };
const ANSWERS: Record<string, () => Answer> = {
  MC01: () => {
    const app = only(allMeta().filter((m) => m.system === "Billing" && m.lifecycle === "experimental" && m.kind === "Service"), "experimental Billing app");
    // the same-named decoy in FraudCheck must exist and differ
    if (num("Billing/FraudCheck/Rollout.cs", /CanaryPercent = (\d+)/) === num(`Billing/${app.app}/Rollout.cs`, /CanaryPercent = (\d+)/)) throw new Error("decoy equals answer");
    return num(`Billing/${app.app}/Rollout.cs`, /CanaryPercent = (\d+)/);
  },
  MC02: () => {
    const app = only(allMeta().filter((m) => m.owner === "Catalog team" && m.lifecycle === "deprecated" && m.kind === "Worker"), "deprecated catalog worker");
    const f = `Catalog/${app.app}/FileLimits.cs`;
    return { file: `${app.app}/FileLimits.cs`, class: cap(f, /class (\w+)/), members: [cap(f, /const int (MaxRows)\b/)] };
  },
  MC03: () => {
    const app = only(allMeta().filter((m) => m.owner === "Identity team" && m.tier === "2" && m.kind === "Api"), "tier 2 identity api");
    const body = cap(`Identity/${app.app}/SelfService.cs`, /ByCustomer =\s*\[([^\]]*)\]/);
    const staff = cap(`Identity/${app.app}/SelfService.cs`, /ByStaff =\s*\[([^\]]*)\]/);
    if ((staff.match(/"/g)?.length ?? 0) / 2 === (body.match(/"/g)?.length ?? 0) / 2) throw new Error("decoy equals answer");
    return (body.match(/"/g)?.length ?? 0) / 2;
  },
  MC04: () => {
    const hits = appDirs.filter((a) => exists(`${a.system}/${a.app}/SendRate.cs`) && num(`${a.system}/${a.app}/SendRate.cs`, /PerMinute = (\d+)/) === 120);
    const a = only(hits, "app with 120 per minute");
    return { app: a.app, team: meta(a.app).owner };
  },
  MC05: () => {
    const app = only(allMeta().filter((m) => m.system === "Warehouse" && m.kind === "Service"), "warehouse service");
    const web = only(allMeta().filter((m) => m.system === "Warehouse" && m.kind === "WebApp"), "warehouse web app");
    if (!exists(`Warehouse/${web.app}/AuditTrail.cs`)) throw new Error("decoy missing");
    const f = `Warehouse/${app.app}/AuditTrail.cs`;
    return { file: `${app.app}/AuditTrail.cs`, class: cap(f, /class (\w+)/), members: [cap(f, /const int (KeepDays)\b/)] };
  },
  MC06: () => {
    const web = only(allMeta().filter((m) => m.owner === "Warehouse team" && m.kind === "WebApp"), "warehouse web app");
    return num(`Warehouse/${web.app}/Worklist.cs`, /class WorklistPaging[\s\S]*?PageSize = (\d+)/);
  },
  MC07: () => {
    const db = only(allMeta().filter((m) => m.owner === "Storefront team" && m.kind === "Database"), "storefront database");
    return num(`Storefront/${db.app}/Retention.cs`, /KeepRevisions = (\d+)/);
  },
  MC08: () => {
    const dep = allMeta().filter((m) => m.lifecycle === "deprecated");
    const withDate = dep.filter((m) => exists(`${m.system}/${m.app}/Sunset.cs`) && /DateOnly SwitchOffOn/.test(read(`${m.system}/${m.app}/Sunset.cs`)));
    if (dep.length !== withDate.length) throw new Error("a deprecated app has no switch-off date");
    // the decoy: a non-deprecated app with a plain end date
    if (meta("ReviewsApi").lifecycle === "deprecated" || !/EndsOn/.test(read("Catalog/ReviewsApi/Experiment.cs"))) throw new Error("decoy missing");
    return withDate.map((m) => m.app);
  },

  HC01: () => {
    const app = only(allMeta().filter((m) => /returns/i.test(m.description)), "returns app");
    const clients = appDirs.filter((a) => /class OrderServiceClient\b/.test(read(appFile(a.app))));
    if (clients.length < 2) throw new Error("OrderServiceClient is not in two apps");
    return num(`Ordering/${app.app}/ClientPolicy.cs`, /MaxAttempts = (\d+)/);
  },
  HC02: () => {
    const v = effective("PaymentsApi", "Webhooks.MaxRedeliveries");
    if (v === num("Billing/PaymentsApi/Webhooks.cs", /MaxRedeliveries \{ get; init; \} = (\d+)/)) throw new Error("override has no effect");
    return v as number;
  },
  HC03: () => {
    if (!/\[Obsolete/.test(read("Billing/LedgerService/BulkImport.cs"))) throw new Error("decoy is not obsolete");
    if (usedOutside("LedgerService", "BulkPosting", "BulkImport.cs") !== 0) throw new Error("decoy is wired in");
    return num("Billing/LedgerService/BulkIntake.cs", /Capacity = (\d+)/);
  },
  HC04: () => {
    const f = "Identity/ProfileApi/Tagline.cs";
    const save = cap(f, /Save\(string tagline\) => ([^;]*);/);
    const first = save.split("??")[0];
    const policyFirst = /policy\.Enforce/.test(first);
    const [policyMax, formMax] = [num(f, /class TaglinePolicy[\s\S]*?MaxLength = (\d+)/), num(f, /class TaglineFormCheck[\s\S]*?MaxLength = (\d+)/)];
    if (!policyFirst || policyMax <= formMax) throw new Error("order or limits differ from the plan");
    return { file: "ProfileApi/Tagline.cs", class: "TaglinePolicy", members: ["Enforce", "MaxLength"] };
  },
  HC05: () => {
    const f = "Shipping/ShipmentApi/Attempts.cs";
    const base = num(f, /Base = (\d+)/);
    const plus = num(f, /Attempts => AttemptBudget\.Base \+ (\d+)/);
    const pair = num(f, /CarrierPair[\s\S]*?Count = (\d+)/);
    if (!/MaxCalls => LabelRetry\.Attempts \* CarrierPair\.Count/.test(read(f))) throw new Error("hop chain changed");
    return (base + plus) * pair;
  },
  HC06: () => {
    if (!/fewer than 10 units/.test(read("Warehouse/StockLevels/README.md"))) throw new Error("stale README line missing");
    return num("Warehouse/StockLevels/Domain.cs", /LowStockThreshold = (\d+)/);
  },
  HC07: () => {
    const callers = allMeta().filter((m) => m.collaborators.includes("LedgerService"));
    const app = only(callers.filter((m) => m.kind === "Worker"), "worker that calls LedgerService");
    for (const c of callers) if (!exists(`${c.system}/${c.app}/RunLimits.cs`)) throw new Error(`decoy missing in ${c.app}`);
    return num(`Billing/${app.app}/RunLimits.cs`, /MaxPerRun = (\d+)/);
  },
  HC08: () => {
    const app = only(allMeta().filter((m) => m.system === "Billing" && m.collaborators.includes("OrderEvents")), "billing app reading OrderEvents");
    return effective(app.app, "Reminders.FirstAfterDays") as number;
  },
  HC09: () => {
    if (!/\[Obsolete/.test(read("Shipping/OrderTracking/LegacyEta.cs"))) throw new Error("decoy is not obsolete");
    if (usedOutside("OrderTracking", "EtaPadding", "LegacyEta.cs") !== 0) throw new Error("decoy is wired in");
    return { file: "OrderTracking/EtaDisplay.cs", class: "EtaDisplay", members: ["PadHours", "Shown"] };
  },
  HC10: () => {
    const readers = allMeta().filter((m) => m.collaborators.includes("StockDb"));
    const ttlSeconds = (m: Meta) => {
      const f = `${m.system}/${m.app}/${m.app === "StockLevels" ? "AvailabilityMemo" : "ReservationMemo"}.cs`;
      const s = /FromSeconds\((\d+)\)/.exec(read(f));
      const mi = /FromMinutes\((\d+)\)/.exec(read(f));
      return s ? Number(s[1]) : Number(mi![1]) * 60;
    };
    const slow = readers.filter((m) => ttlSeconds(m) > 60).map((m) => m.app);
    // decoy: PickingApp has a longer memo but does not read StockDb
    if (!exists("Warehouse/PickingApp/TaskMemo.cs") || readers.some((m) => m.app === "PickingApp")) throw new Error("decoy missing");
    return slow;
  },
  HC11: () => {
    const v = effective("CheckoutApi", "Payments.AlternativeMethods") as string[];
    if (v.length === 2 || v.length === 3) throw new Error("override has no effect");
    return v.length;
  },
  HC12: () => {
    const f = "Storefront/MobileBff/Paging.cs";
    if (!/UpstreamPaging\.Clamp\(requested\)/.test(read(f)) || !/PageRequestRules\.Check\(requested\)/.test(read(f))) throw new Error("pipeline changed");
    return Math.min(num(f, /MaxPageSize = (\d+)/), num(f, /MaxPerCall = (\d+)/));
  },
};

// ------------------------------------------------------------------ task comparison
const norm = (s: string) => s.trim().replace(/[`*]/g, "").toLowerCase();
const numOf = (s: unknown) => { const m = /-?\d[\d,_]*(\.\d+)?/.exec(String(s)); return m ? Number(m[0].replace(/[,_]/g, "")) : NaN; };

function compare(task: any, got: Answer): string | null {
  const e = task.expect;
  switch (task.format) {
    case "count":
      return typeof got === "number" && got === e.count ? null : `count: expect ${e.count}, code says ${JSON.stringify(got)}`;
    case "value": {
      const ok = [e.value, ...(e.alt ?? [])].some((v: string) =>
        Number.isNaN(numOf(got)) ? norm(String(v)) === norm(String(got)) : numOf(v) === numOf(got));
      const primary = Number.isNaN(numOf(got)) ? norm(String(e.value)) === norm(String(got)) : numOf(e.value) === numOf(got);
      return ok && primary ? null : `value: expect ${e.value}, code says ${JSON.stringify(got)}`;
    }
    case "apps": {
      const a = [...e.apps].map(norm).sort().join(","), b = [...(got as string[])].map(norm).sort().join(",");
      return a === b ? null : `apps: expect ${a}, code says ${b}`;
    }
    case "app-team": {
      const g = got as { app: string; team: string };
      return norm(g.app) === norm(e.app) && norm(g.team) === norm(e.team) ? null : `app-team: expect ${e.app}/${e.team}, code says ${g.app}/${g.team}`;
    }
    case "location": {
      const g = got as { file: string; class: string; members: string[] };
      if (g.file !== e.file) return `location file: expect ${e.file}, code says ${g.file}`;
      if (norm(g.class) !== norm(e.class)) return `location class: expect ${e.class}, code says ${g.class}`;
      // every expected member must appear in the file
      const text = readAnyFile(e.file);
      const undeclared = (e.members as string[]).filter((m) => !new RegExp(`\\b${m}\\b`).test(text));
      return undeclared.length ? `members not in file: ${undeclared.join(", ")}` : null;
    }
    default:
      return `unknown format ${task.format}`;
  }
}

/** expect.file is relative to the system folder: find the one system that has it. */
function readAnyFile(rel: string): string {
  const hits = systems.filter((s) => exists(`${s}/${rel}`));
  if (hits.length !== 1) throw new Error(`${rel}: found in ${hits.length} systems`);
  return read(`${hits[0]}/${rel}`);
}

// ------------------------------------------------------------------ architecture untouched
function git(args: string[]): string {
  const r = spawnSync("git", args, { cwd: repoRoot, encoding: "utf8" });
  return r.stdout ?? "";
}

function archGuard(): string[] {
  const problems: string[] = [];
  const attr = /\[(Meta|Responsibility|Collaborator|assembly)\b/;
  // 1. no attribute line added or removed in the working tree
  for (const l of git(["diff", "-U0", "--", "evals/sample-data/*.cs"]).split("\n"))
    if (/^[+-][^+-]/.test(l) && attr.test(l)) problems.push(`attribute line in diff: ${l}`);
  // 2. new (untracked) files carry no attribute, and no project or solution file was added or changed
  const untracked = git(["ls-files", "--others", "--exclude-standard", "--", "evals/sample-data"]).split("\n").filter(Boolean);
  for (const f of untracked) {
    if (/\.(sln|slnx|csproj|props|targets)$/.test(f)) problems.push(`new project file: ${f}`);
    if (f.endsWith(".cs") && attr.test(readFileSync(join(repoRoot, f), "utf8"))) problems.push(`attribute in new file: ${f}`);
  }
  const changed = git(["diff", "--name-only", "--", "evals/sample-data"]).split("\n").filter(Boolean);
  for (const f of changed) if (/\.(sln|slnx|csproj|props|targets|cs)$/.test(f)) problems.push(`existing code or project file modified: ${f}`);
  // 3. existing planted facts are not moved: edits to tracked files are pure additions (plus the closing brace of a JSON file)
  const removed = git(["diff", "-U0", "--", "evals/sample-data/*.cs"]).split("\n").filter((l) => /^-[^-]/.test(l));
  for (const l of removed) if (l.slice(1).trim() !== "}") problems.push(`line removed or changed: ${l.trim()}`);
  return problems;
}

// ------------------------------------------------------------------ main
function loadTasks(): any[] {
  const all: any[] = [];
  for (const f of TASK_FILES) {
    const p = join(evalsDir, f);
    if (!existsSync(p)) { console.error(`missing ${f}`); process.exit(1); }
    all.push(...((Bun as any).YAML.parse(readFileSync(p, "utf8")) as any[]));
  }
  return all;
}

// Haya's view of the code must match the code. `dir` is a `haya cache build` directory; its type graphs list every class with
// its source file and line. (1) Every node's line must hold its name. (2) For each task that cites a FACTS row, say whether
// Haya's data points at the type (and so the file) that holds the answer. Answers in config or docs are reported, not failed:
// Haya does not index those files, but the task is still fair when the type or app points the agent there.
function fromCache(dir: string | undefined, fail: (m: string) => void) {
  if (!dir) { fail("--from-cache needs a cache directory"); return; }
  const idx = JSON.parse(readFileSync(join(resolve(dir), "index.json"), "utf8"));
  const nodes: { app: string; name: string; source: string; line: number }[] = idx.typeGraphs.flatMap((g: any) => g.nodes.map((n: any) => ({ app: g.app, name: n.name, source: n.source, line: n.line })));
  let bad = 0;
  for (const n of nodes) {
    const f = join(sampleDir, n.source);
    const lines = existsSync(f) ? readFileSync(f, "utf8").split("\n") : [];
    const text = lines.slice(Math.max(0, n.line - 3), n.line + 1).join("\n");   // attributes can sit above the declaration
    if (!new RegExp(`\\b${n.name.replace(/[^\w]/g, ".")}\\b`).test(text)) { if (bad++ < 5) fail(`haya lists ${n.name} at ${n.source}:${n.line} but the code does not declare it there`); }
  }
  console.log(bad ? `FAIL  ${bad} of ${nodes.length} types are not where Haya says` : `ok    all ${nodes.length} types Haya lists are declared at the file and line it gives`);
  const prefix: Record<string, string> = { ANL: "Analytics", BIL: "Billing", CAT: "Catalog", IDN: "Identity", NTF: "Notifications", ORD: "Ordering", SHP: "Shipping", STF: "Storefront", WHS: "Warehouse" };
  for (const t of tasks) {
    if (!t.fact) continue;
    const sys = prefix[t.fact.slice(0, 3)];
    const row = read(`${sys}/FACTS.md`).split("\n").find((l) => l.startsWith(`| ${t.fact} |`));
    if (!row) continue;
    const cells = row.split("|").map((c: string) => c.trim());
    const file = /^([\w./]+\.\w+)/.exec(cells[4])?.[1];
    const cls = cells[5].split(/[,(]/)[0].trim().split(".")[0];
    const source = `${sys}/${file}`;
    if (!file || !file.endsWith(".cs")) { console.log(`note  ${t.id}: answer is in ${file} (not C#; Haya points at the app, not the file)`); continue; }
    const hit = nodes.find((n) => n.source === source && n.name === cls);
    if (hit) console.log(`ok    ${t.id}: Haya has ${cls} at ${hit.source}:${hit.line}`);
    else console.log(`note  ${t.id}: ${cls} is not a type in ${source} in Haya's data (answer reached through ${cells[5]})`);
  }
}

function usage(): never {
  console.log("usage: bun evals/code-check.ts --validate [--arch] [--from-cache <dir>] | --answers");
  process.exit(0);
}

const argv = Bun.argv.slice(2);
if (argv.includes("--help") || argv.length === 0) usage();
const tasks = loadTasks();

if (argv.includes("--answers")) {
  for (const t of tasks) {
    try { console.log(t.id, JSON.stringify(ANSWERS[t.id]())); } catch (e) { console.log(t.id, "ERROR", (e as Error).message); }
  }
  process.exit(0);
}

if (argv.includes("--validate")) {
  let failures = 0;
  const fail = (m: string) => { failures++; console.log(`FAIL  ${m}`); };
  const ids = new Set<string>();
  const expectedIds = [...Array(8)].map((_, i) => `MC0${i + 1}`).concat([...Array(12)].map((_, i) => `HC${String(i + 1).padStart(2, "0")}`));
  for (const id of expectedIds) if (!tasks.some((t) => t.id === id)) fail(`task ${id} is missing`);

  for (const t of tasks) {
    if (ids.has(t.id)) fail(`${t.id}: duplicate id`);
    ids.add(t.id);
    const tier = t.id.startsWith("MC") ? "medium" : "hard";
    if (t.tier !== tier) fail(`${t.id}: tier should be ${tier}`);
    if (!["location", "app-team", "apps", "count", "value"].includes(t.format)) fail(`${t.id}: format ${t.format}`);
    if (/haya/i.test(t.prompt)) fail(`${t.id}: prompt mentions Haya`);
    if (/\.cs\b|\.json\b|\//.test(t.prompt)) fail(`${t.id}: prompt gives away a path`);
    const fn = ANSWERS[t.id];
    if (!fn) { fail(`${t.id}: no recomputation`); continue; }
    let msg: string | null;
    try { msg = compare(t, fn()); } catch (e) { msg = (e as Error).message; }
    if (msg) fail(`${t.id}: ${msg}`);
    else console.log(`ok    ${t.id}  ${t.format.padEnd(8)} ${JSON.stringify(t.expect)}`);
    // the FACTS row it cites exists
    if (t.fact) {
      const prefix: Record<string, string> = { ANL: "Analytics", BIL: "Billing", CAT: "Catalog", IDN: "Identity", NTF: "Notifications", ORD: "Ordering", SHP: "Shipping", STF: "Storefront", WHS: "Warehouse" };
      const sys = prefix[t.fact.slice(0, 3)];
      if (!sys || !new RegExp(`^\\| ${t.fact} \\|`, "m").test(read(`${sys}/FACTS.md`))) fail(`${t.id}: fact ${t.fact} not in FACTS.md`);
    }
  }

  // every Hard-tier FACTS row points at a real file and its line holds the text of the class.member
  for (const s of systems) {
    const text = read(`${s}/FACTS.md`);
    const idx = text.indexOf("## Hard-tier facts");
    if (idx < 0) continue;
    for (const row of text.slice(idx).split("\n").filter((l) => /^\| [A-Z]{3}-\d+ \|/.test(l))) {
      const cells = row.split("|").map((c) => c.trim());
      const fileLine = /^([\w./]+\.\w+):(\d+)/.exec(cells[4]);
      if (!fileLine) { fail(`${cells[1]}: no file:line`); continue; }
      const path = `${s}/${fileLine[1]}`;
      if (!exists(path)) { fail(`${cells[1]}: ${path} missing`); continue; }
      const lines = read(path).split("\n");
      const sym = cells[5].split(/[,(]/)[0].trim().split(".").pop()!;
      if (!(lines[Number(fileLine[2]) - 1] ?? "").includes(sym) && !path.endsWith("README.md") && !/Domain\.cs$/.test(path) && !path.endsWith(".json"))
        fail(`${cells[1]}: line ${fileLine[2]} of ${path} does not mention ${sym}`);
    }
  }

  const ci = argv.indexOf("--from-cache");
  if (ci >= 0) fromCache(argv[ci + 1], fail);

  const arch = archGuard();
  for (const p of arch) fail(`architecture: ${p}`);
  if (!arch.length) console.log("ok    architecture: no attribute, project or solution file touched; existing lines only extended");

  if (argv.includes("--arch")) {
    const r = spawnSync("bun", [join(sampleDir, "check.ts"), "--no-build"], { cwd: repoRoot, encoding: "utf8" });
    process.stdout.write(r.stdout ?? "");
    if (r.status !== 0) fail(`architecture: sample-data/check.ts exited ${r.status}\n${r.stderr ?? ""}`);
  }

  console.log(failures ? `\n${failures} failure(s)` : `\nall ${tasks.length} tasks verified against the code`);
  process.exit(failures ? 1 : 0);
}
usage();
