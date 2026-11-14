// Offline retrieval check (no agents, no LLM cost): does `haya query find` rank the target entity in the top k, in
// lexical and in hybrid (BM25 + semantic) mode? Queries are the task prompts from tasks.yaml plus hand-written
// paraphrases that share no identifier or responsibility word with their target (the vocabulary-mismatch case).
//
//   bun evals/retrieval.ts [--out <dir>] [--tool <Haya.Tool.dll>] [--rebuild] [--verbose]
//
// Indexes are built sequentially (Roslyn crashes on concurrent loads) from evals/sample-data into <out>/index-lexical and
// <out>/index-hybrid (default evals/results/retrieval, git-ignored); sample-data itself is never written to.
import { existsSync, mkdirSync, readFileSync, readdirSync, rmSync, statSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";

const ROOT = resolve(dirname(import.meta.path), "..");
const args: Record<string, string | boolean> = {};
for (let i = 2; i < process.argv.length; i++) {
  const a = process.argv[i];
  if (a.startsWith("--")) { const n = process.argv[i + 1]; if (n === undefined || n.startsWith("--")) args[a.slice(2)] = true; else { args[a.slice(2)] = n; i++; } }
}
const OUT = resolve(String(args.out ?? join(ROOT, "evals/results/retrieval")));
const TOOL = resolve(String(args.tool ?? join(ROOT, "src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll")));
const SAMPLE = join(ROOT, "evals/sample-data");
const KS = [1, 5, 10];

type Task = { id: string; kind: string; subtype?: string; tags?: string[]; prompt: string; format: string; expect: any };
const tasks: Task[] = (Bun as any).YAML.parse(readFileSync(join(ROOT, "evals/tasks.yaml"), "utf8"));

const apps = new Set<string>();
const slns: string[] = [];
for (const sys of readdirSync(SAMPLE).sort()) {
  if (sys === "Stubs" || !statSync(join(SAMPLE, sys)).isDirectory()) continue;
  for (const app of readdirSync(join(SAMPLE, sys)).sort()) {
    const sln = join(SAMPLE, sys, app, `${app}.sln`);
    if (existsSync(sln)) { apps.add(app); slns.push(relative(SAMPLE, sln)); }
  }
}

// A query with the entities that count as a hit: a type with that name, or anything (app or type) inside that app.
type Q = { id: string; group: string; query: string; types: string[]; apps: string[] };
const queries: Q[] = [];
for (const t of tasks) {
  if (t.kind === "localization") queries.push({ id: t.id, group: t.tags?.includes("vocab-mismatch") ? "loc-vocab" : "loc-literal", query: t.prompt, types: [t.expect.class], apps: [] });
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

function run(argv: string[], cwd?: string) {
  const t0 = performance.now();
  const r = Bun.spawnSync(argv, { cwd, stdout: "pipe", stderr: "pipe" });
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
    console.log(`building the ${mode} index...`);
    ms = run(["dotnet", TOOL, "index", "--search", mode, "--index", dir, ...slns], SAMPLE).ms;
  }
  stats[mode] = { ms, mb: du(dir) / 1e6 };
}

type Hit = { name: string; app?: string };
function find(mode: string, query: string): Hit[] {
  const { out } = run(["dotnet", TOOL, "query", "find", "--json", "--limit", "10", "--mode", mode, "--index", join(OUT, `index-${mode}`), query]);
  return JSON.parse(out).hits;
}
const lc = (s?: string) => (s ?? "").toLowerCase();
function rank(q: Q, hits: Hit[]): number | null {   // 1-based rank of the first hit that counts, or null
  const i = hits.findIndex((h) => q.types.some((t) => lc(h.name) === lc(t)) || q.apps.some((a) => lc(h.app) === lc(a) || lc(h.name) === lc(a)));
  return i < 0 ? null : i + 1;
}

const ranks: Record<string, Map<string, number | null>> = { lexical: new Map(), hybrid: new Map() };
for (const mode of ["lexical", "hybrid"]) for (const q of queries) ranks[mode].set(q.id, rank(q, find(mode, q.query)));

const groups = ["loc-literal", "loc-vocab", "architecture", "paraphrase"];
const pct = (n: number, d: number) => (d ? `${Math.round((100 * n) / d)}%` : "-");
const rows: string[] = ["| group | n | mode | " + KS.map((k) => `recall@${k}`).join(" | ") + " |", "|---|---|---|" + KS.map(() => "---").join("|") + "|"];
for (const g of [...groups, "all"]) {
  const qs = queries.filter((q) => g === "all" || q.group === g);
  for (const mode of ["lexical", "hybrid"])
    rows.push(`| ${g} | ${qs.length} | ${mode} | ` + KS.map((k) => { const hit = qs.filter((q) => { const r = ranks[mode].get(q.id); return r !== null && r! <= k; }).length; return `${pct(hit, qs.length)} (${hit}/${qs.length})`; }).join(" | ") + " |");
}
console.log("\n" + rows.join("\n"));
console.log("\nrank of the target (- = not in top 10), lexical -> hybrid, where they differ or either missed:");
for (const q of queries) {
  const a = ranks.lexical.get(q.id), b = ranks.hybrid.get(q.id);
  if (a !== b || a === null || args.verbose) console.log(`  ${q.id} [${q.group}] ${a ?? "-"} -> ${b ?? "-"}  ${q.query.slice(0, 70).replace(/\s+/g, " ")}`);
}
console.log("\nindex build (sequential, one process each):");
for (const m of ["lexical", "hybrid"]) console.log(`  ${m}: ${Number.isNaN(stats[m].ms) ? "reused" : (stats[m].ms / 1000).toFixed(1) + " s"}, ${stats[m].mb.toFixed(1)} MB on disk (the semantic model is not inside the index)`);
