// Offline retrieval check (no agents, no LLM cost): does `haya find` rank the target in the top k, in lexical and
// in hybrid (BM25 + semantic) mode, and how does ferret (ripgrep-compatible, ranked --lex/--sem/--hybrid) compare?
// Queries are the task prompts from tasks.yaml (and the `location` tasks of tasks-code-*.yaml) plus hand-written paraphrases that share no identifier or responsibility
// word with their target (the vocabulary-mismatch case).
//
//   bun evals/retrieval.ts [--out <dir>] [--tool <Haya.Tool.dll>] [--rebuild] [--verbose]
//
// Measured, over the same queries:
//   1. entity level, haya lexical and hybrid only: rank of the first hit that is the target type, or the target app / a
//      type in it. This is the regression table; its numbers must not change unless haya or the corpus changes.
//   2. file level, five modes (haya lexical, haya hybrid, ferret --lex, --sem, --hybrid): rank of the first FILE that
//      counts. Localization: the file `expect.file` from tasks.yaml. Architecture / paraphrase: any file in a target
//      app's folder. Haya hits are ranked entities; a type hit's `source` is its file. An app hit has no `source`, so it
//      counts as a file-level hit when its app is a target app (stated again in the output).
//   3. decoys: for some localization queries a known wrong file; prints target rank vs decoy rank per mode.
//
// `haya find` returns results grouped by kind (systems, apps, owners, types), not one ranked list, caps types at 5 and the
// other groups at 20, and has no --limit or --mode: the search mode is fixed when the cache is built. So recall is measured
// to k = 5, and a target counts at its rank inside its own group (a type target in `types`, an app target in `apps`, or a type
// inside that app in `types`); where both exist the better rank is used.
//
// Haya caches are built sequentially (Roslyn crashes on concurrent loads) with `haya cache build --search <mode>` from
// evals/sample-data into <out>/index-lexical and <out>/index-hybrid (default evals/results/retrieval, git-ignored);
// sample-data is never written to. Ferret searches a filtered copy of sample-data in <out>/ferret-src (same exclusions as an agent work dir) with its
// indexes prebuilt by `ferret --index --hybrid`.
//
// Env: FERRET_MODEL_DIR (default ~/.cache/ferret/models/bge-small-en-v1.5-int8), FERRET_CACHE_DIR is forced to
// <out>/ferret-cache, FERRET_OFFLINE=1 is forced. Needs `dotnet`, the Haya.Tool dll and `ferret` on PATH.
import { cpSync, existsSync, mkdirSync, readFileSync, readdirSync, rmSync, statSync } from "node:fs";
import { homedir } from "node:os";
import { basename, dirname, join, relative, resolve } from "node:path";

const ROOT = resolve(dirname(import.meta.path), "..");
const args: Record<string, string | boolean> = {};
for (let i = 2; i < process.argv.length; i++) {
  const a = process.argv[i];
  if (a.startsWith("--")) { const n = process.argv[i + 1]; if (n === undefined || n.startsWith("--")) args[a.slice(2)] = true; else { args[a.slice(2)] = n; i++; } }
}
const OUT = resolve(String(args.out ?? join(ROOT, "evals/results/retrieval")));
const TOOL = resolve(String(args.tool ?? join(ROOT, "src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll")));
const SAMPLE = join(ROOT, "evals/sample-data");
const KS = [1, 3, 5];

type Task = { id: string; kind: string; subtype?: string; tags?: string[]; prompt: string; format: string; expect: any };
const loadTasks = (f: string): Task[] => existsSync(join(ROOT, "evals", f)) ? (Bun as any).YAML.parse(readFileSync(join(ROOT, "evals", f), "utf8")) ?? [] : [];
const tasks: Task[] = [...loadTasks("tasks.yaml"), ...loadTasks("tasks-code-medium.yaml"), ...loadTasks("tasks-code-hard.yaml")];

const apps = new Set<string>();
const appDirs = new Map<string, string>();   // app name -> "<System>/<App>" relative to sample-data
const slns: string[] = [];
for (const sys of readdirSync(SAMPLE).sort()) {
  if (sys === "Stubs" || !statSync(join(SAMPLE, sys)).isDirectory()) continue;
  for (const app of readdirSync(join(SAMPLE, sys)).sort()) {
    const sln = join(SAMPLE, sys, app, `${app}.sln`);
    if (existsSync(sln)) { apps.add(app); appDirs.set(app, `${sys}/${app}`); slns.push(relative(SAMPLE, sln)); }
  }
}

// A query with the entities that count as a hit: a type with that name, or anything (app or type) inside that app.
type Q = { id: string; group: string; query: string; types: string[]; apps: string[]; file?: string };
const queries: Q[] = [];
for (const t of tasks) {
  if (t.kind === "localization") queries.push({ id: t.id, group: t.tags?.includes("vocab-mismatch") ? "loc-vocab" : "loc-literal", query: t.prompt, types: [t.expect.class], apps: [], file: t.expect.file });
  else if (t.kind === "code" && t.format === "location") queries.push({ id: t.id, group: "code-loc", query: t.prompt, types: [t.expect.class], apps: [], file: t.expect.file });
  else if (t.kind === "system" && ["routing", "ownership", "impact"].includes(t.subtype ?? "")) {
    const target: string[] = (t.format === "apps" ? t.expect.apps : [t.expect.app]).filter((e: string) => apps.has(e));
    if (target.length) queries.push({ id: t.id, group: "architecture", query: t.prompt, types: [], apps: target });
  }
}
// Paraphrases: no identifier word and no word of the target's responsibility appears in the query.
const PARAPHRASES: [string, string[]][] = [
  ["the thing that blocks dodgy orders", ["FraudCheck"]],
  ["posts letters into people's inboxes", ["EmailGateway"]],
  ["keeps the books of money moving in and out", ["LedgerService"]],
  ["pictures resized for different screens", ["ImageService"]],
  ["proves that a visitor is who they claim to be", ["AuthApi"]],
  ["customers sending items back", ["ReturnsApi"]],
  ["tells shoppers where their parcel is right now", ["OrderTracking"]],
  ["putting items aside so nobody else can buy them", ["StockReservation"]],
  ["star scores and comments from buyers", ["ReviewsApi"]],
  ["giving a customer their money back", ["RefundService"]],
  ["pinging people's phones with short notes", ["SmsGateway"]],
  ["the quick temporary store of what shoppers intend to buy", ["BasketCache"]],
  ["where the numbers for management dashboards live", ["DataWarehouse"]],
  ["adjusting what things cost based on promotions", ["PricingService", "PricingRules"]],
  ["chooses which courier carries the parcel", ["CarrierGateway"]],
  ["the place where shoppers edit who they are", ["ProfileApi"]],
];
PARAPHRASES.forEach(([query, targets], i) => queries.push({ id: `P${String(i + 1).padStart(2, "0")}`, group: "paraphrase", query, types: [], apps: targets }));

function run(argv: string[], cwd?: string, env?: Record<string, string>) {
  const t0 = performance.now();
  const r = Bun.spawnSync(argv, { cwd, stdout: "pipe", stderr: "pipe", ...(env ? { env: { ...(process.env as Record<string, string>), ...env } } : {}) });
  if (r.exitCode !== 0) throw new Error(`${argv.join(" ")} failed (${r.exitCode}):\n${r.stdout}\n${r.stderr}`);
  return { out: r.stdout.toString(), ms: performance.now() - t0 };
}
function du(dir: string): number {
  let n = 0;
  for (const e of readdirSync(dir, { withFileTypes: true })) n += e.isDirectory() ? du(join(dir, e.name)) : statSync(join(dir, e.name)).size;
  return n;
}

const stats: Record<string, { ms: number; mb: number }> = {};
for (const mode of ["lexical", "hybrid"]) {   // sequential on purpose
  const dir = join(OUT, `index-${mode}`);
  if (args.rebuild) rmSync(dir, { recursive: true, force: true });
  let ms = NaN;
  if (!existsSync(join(dir, "index.json"))) {
    mkdirSync(dir, { recursive: true });
    console.log(`building the ${mode} cache...`);
    ms = run(["dotnet", TOOL, "cache", "build", "--search", mode, "--cache", dir, ...slns], SAMPLE, mode === "hybrid" ? { FERRET_OFFLINE: "" } : undefined).ms;
  }
  stats[mode] = { ms, mb: du(dir) / 1e6 };
}

// Same exclusions as the agent work dirs (evals/run.ts EXCLUDE, matched by basename at every level). Keep in sync.
const EXCLUDE = new Set(["bin", "obj", "FACTS.md", "CONVENTIONS.md", "README.md", "check.ts", "Directory.Build.props", ".DS_Store"]);
const FERRET_SRC = join(OUT, "ferret-src");
const FERRET_ENV = {
  ...process.env,
  FERRET_CACHE_DIR: join(OUT, "ferret-cache"),
  FERRET_MODEL_DIR: process.env.FERRET_MODEL_DIR ?? join(homedir(), ".cache/ferret/models/bge-small-en-v1.5-int8"),
  FERRET_OFFLINE: "1",
};
if (args.rebuild) { rmSync(FERRET_SRC, { recursive: true, force: true }); rmSync(join(OUT, "ferret-cache"), { recursive: true, force: true }); }
let ferretMs = NaN;
if (!existsSync(FERRET_SRC)) {
  rmSync(join(OUT, "ferret-cache"), { recursive: true, force: true });
  cpSync(SAMPLE, FERRET_SRC, { recursive: true, filter: (src) => !EXCLUDE.has(basename(src)) });
}
if (!existsSync(join(OUT, "ferret-cache"))) {
  mkdirSync(join(OUT, "ferret-cache"), { recursive: true });
  console.log("building the ferret indexes (lexical + semantic)...");
  const t0 = performance.now();
  const r = Bun.spawnSync(["ferret", "--index", "--hybrid", FERRET_SRC], { stdout: "pipe", stderr: "pipe", env: FERRET_ENV });
  if (r.exitCode !== 0) throw new Error(`ferret --index failed:\n${r.stdout}\n${r.stderr}`);
  ferretMs = performance.now() - t0;
}
const ferretMb = du(join(OUT, "ferret-cache")) / 1e6 - (existsSync(join(OUT, "ferret-cache/models")) ? du(join(OUT, "ferret-cache/models")) / 1e6 : 0);

type Hit = { kind?: string; name: string; app?: string; source?: string };
// One list per group, each in rank order. The terms are passed as separate words, as an agent would type them.
function find(mode: string, query: string): { apps: Hit[]; types: Hit[] } {
  const words = query.split(/\s+/).filter((w) => w && !w.startsWith("-"));
  const env = mode === "hybrid" ? { FERRET_OFFLINE: "1", FERRET_MODEL_DIR: String(FERRET_ENV.FERRET_MODEL_DIR) } : undefined;
  const { out } = run(["dotnet", TOOL, "find", "--json", "--cache", join(OUT, `index-${mode}`), ...words], SAMPLE, env);
  const j = JSON.parse(out);
  return { apps: j.apps.items, types: j.types.items };
}
const lc = (s?: string) => (s ?? "").toLowerCase();
// 1-based rank of the first hit that counts inside its own group (types, apps), the better of the two, or null past k = 5.
function rank(q: Q, hits: { apps: Hit[]; types: Hit[] }): number | null {
  const inTypes = hits.types.findIndex((h) => q.types.some((t) => lc(h.name) === lc(t)) || q.apps.some((a) => lc(h.app) === lc(a)));
  const inApps = hits.apps.findIndex((h) => q.apps.some((a) => lc(h.name) === lc(a)));
  const best = [inTypes, inApps].filter((i) => i >= 0).map((i) => i + 1);
  const r = best.length ? Math.min(...best) : null;
  return r !== null && r <= Math.max(...KS) ? r : null;
}

const MODES = ["lexical", "hybrid"];
const hits: Record<string, Map<string, { apps: Hit[]; types: Hit[] }>> = { lexical: new Map(), hybrid: new Map() };
for (const mode of MODES) for (const q of queries) hits[mode].set(q.id, find(mode, q.query));
const ranks: Record<string, Map<string, number | null>> = { lexical: new Map(), hybrid: new Map() };
for (const mode of MODES) for (const q of queries) ranks[mode].set(q.id, rank(q, hits[mode].get(q.id)!));

const groups = ["loc-literal", "loc-vocab", "code-loc", "architecture", "paraphrase"];
const pct = (n: number, d: number) => (d ? `${Math.round((100 * n) / d)}%` : "-");
function table(modes: string[], rk: Record<string, Map<string, number | null>>): string {
  const rows: string[] = ["| group | n | mode | " + KS.map((k) => `recall@${k}`).join(" | ") + " |", "|---|---|---|" + KS.map(() => "---").join("|") + "|"];
  for (const g of [...groups, "all"]) {
    const qs = queries.filter((q) => g === "all" || q.group === g);
    for (const mode of modes)
      rows.push(`| ${g} | ${qs.length} | ${mode} | ` + KS.map((k) => { const hit = qs.filter((q) => { const r = rk[mode].get(q.id); return r !== null && r! <= k; }).length; return `${pct(hit, qs.length)} (${hit}/${qs.length})`; }).join(" | ") + " |");
  }
  return rows.join("\n");
}
console.log("\nENTITY LEVEL (haya only): hit = the target type, or the target app / a type in it\n\n" + table(MODES, ranks));
console.log("\nrank of the target (- = not in top 5), lexical -> hybrid, where they differ or either missed:");
for (const q of queries) {
  const a = ranks.lexical.get(q.id), b = ranks.hybrid.get(q.id);
  if (a !== b || a === null || args.verbose) console.log(`  ${q.id} [${q.group}] ${a ?? "-"} -> ${b ?? "-"}  ${q.query.slice(0, 70).replace(/\s+/g, " ")}`);
}

// ---- file level -----------------------------------------------------------------------------------------------------
const norm = (p: string) => p.replace(/\\/g, "/").replace(/^(\.\/)+/, "");
const endsWithSeg = (p: string, suffix: string) => { const a = norm(p), b = norm(suffix); return a === b || a.endsWith("/" + b); };
const inDir = (p: string, dir: string) => norm(p).startsWith(dir + "/");
const FMODES = ["haya-lexical", "haya-hybrid", "ferret-lex", "ferret-sem", "ferret-hybrid"];

// Ranked list of files for one mode. Haya: one entry per hit (`file` is the hit's source; undefined for app/system hits,
// which have none; `app` is set for app hits so they can still count). Ferret: distinct files in first-seen order.
type Entry = { file?: string; appHit?: string; grp?: string };
function ferretFiles(flag: string, query: string): Entry[] {
  const r = Bun.spawnSync(["ferret", flag, query, "--jsonl", "--limit", "10", "."], { cwd: FERRET_SRC, stdout: "pipe", stderr: "pipe", env: FERRET_ENV });
  if (r.exitCode !== 0 && r.exitCode !== 1) throw new Error(`ferret ${flag} failed (${r.exitCode}): ${r.stderr}`);
  const seen: string[] = [];
  for (const line of r.stdout.toString().split("\n")) { if (!line.trim()) continue; const f = norm(JSON.parse(line).file); if (!seen.includes(f)) seen.push(f); }
  return seen.slice(0, 10).map((file) => ({ file }));
}
function entries(mode: string, q: Q): Entry[] {
  if (mode.startsWith("haya-")) {
    const h = hits[mode.slice(5)].get(q.id)!;
    return [...h.types.map((x) => ({ grp: "types", file: x.source ? norm(x.source) : undefined })), ...h.apps.map((x) => ({ grp: "apps", appHit: x.name }))];
  }
  return ferretFiles("--" + mode.slice(7), q.query);
}
function isTarget(q: Q, e: Entry): boolean {
  if (q.file) return !!e.file && endsWithSeg(e.file, q.file);
  const dirs = q.apps.map((a) => appDirs.get(a)).filter((d): d is string => !!d);
  // Haya app hits have no source: count them when the app itself is a target.
  return (!!e.file && dirs.some((d) => inDir(e.file!, d))) || (!!e.appHit && q.apps.some((a) => lc(a) === lc(e.appHit)));
}
// Rank inside its own group (haya: types or apps, the better one; ferret has a single list), null past k = 5.
const rankOf = (es: Entry[], f: (e: Entry) => boolean) => {
  const best: number[] = [];
  for (const g of new Set(es.map((e) => e.grp ?? ""))) { const i = es.filter((e) => (e.grp ?? "") === g).findIndex(f); if (i >= 0) best.push(i + 1); }
  const r = best.length ? Math.min(...best) : null;
  return r !== null && r <= Math.max(...KS) ? r : null;
};

// Known wrong-but-plausible files for some localization queries (file suffixes).
const DECOYS: Record<string, string> = {
  L03: "PaymentGateway/Options.cs", L09: "AuthApi/Options.cs", L04: "LedgerService/LedgerService.cs",
  L06: "ImageService/ImageService.cs", L10: "SmsGateway/SmsGateway.cs",
};

const fEntries: Record<string, Map<string, Entry[]>> = {};
const fRanks: Record<string, Map<string, number | null>> = {};
for (const m of FMODES) { fEntries[m] = new Map(); fRanks[m] = new Map(); for (const q of queries) { const es = entries(m, q); fEntries[m].set(q.id, es); fRanks[m].set(q.id, rankOf(es, (e) => isTarget(q, e))); } }

console.log("\nFILE LEVEL (all five modes): hit = file `expect.file` (localization) or a file in a target app's folder (architecture, paraphrase).");
console.log("Haya hits are ranked per group (types, apps); a type hit counts by its `source`. An app hit has no `source`: it counts as a file-level hit when its app is the target.\n");
console.log(table(FMODES, fRanks));

console.log("\nfile rank of the target (- = not in top 5): " + FMODES.join(" | ") + ", where modes differ or any missed:");
for (const q of queries) {
  const rs = FMODES.map((m) => fRanks[m].get(q.id));
  if (args.verbose || rs.some((r) => r === null) || new Set(rs).size > 1) console.log(`  ${q.id} [${q.group}] ` + rs.map((r) => String(r ?? "-").padStart(2)).join(" | ") + `  ${q.query.slice(0, 60).replace(/\s+/g, " ")}`);
}

console.log("\ndecoys: target rank / decoy rank per mode (- = not in top 5; ! = decoy outranks target or target missing while decoy found):");
console.log("  query  decoy                              " + FMODES.map((m) => m.padEnd(14)).join(""));
for (const [id, decoy] of Object.entries(DECOYS)) {
  const q = queries.find((x) => x.id === id);
  if (!q) continue;
  const cells = FMODES.map((m) => {
    const es = fEntries[m].get(id)!;
    const t = fRanks[m].get(id), d = rankOf(es, (e) => !!e.file && endsWithSeg(e.file, decoy));
    const bad = d !== null && (t === null || d < t);
    return `${t ?? "-"}/${d ?? "-"}${bad ? " !" : ""}`.padEnd(14);
  });
  console.log(`  ${id}    ${decoy.padEnd(34)}` + cells.join(""));
}

console.log("\ncache build (sequential, one process each):");
for (const m of MODES) console.log(`  haya ${m}: ${Number.isNaN(stats[m].ms) ? "reused" : (stats[m].ms / 1000).toFixed(1) + " s"}, ${stats[m].mb.toFixed(1)} MB on disk (the semantic model is not inside the index)`);
console.log(`  ferret lexical+semantic (--index --hybrid): ${Number.isNaN(ferretMs) ? "reused" : (ferretMs / 1000).toFixed(1) + " s"}, ${ferretMb.toFixed(1)} MB on disk (model excluded)`);
