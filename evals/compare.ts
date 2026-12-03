// Paired comparison of two arms (default cli vs mcp) from two results.jsonl files (or run dirs). No dependencies.
//   bun evals/compare.ts <results-a.jsonl|dir> <results-b.jsonl|dir> [--a cli] [--b mcp] [--tier hard]
//   bun evals/compare.ts --selftest
// Rows are paired by task: each side's value for a task is the mean over its repeats; only tasks present on both sides count.
// Reported per model and per tier (and all tiers): accuracy (strict `correct`), cost, turns, tokens, output tokens, tool calls,
// tool errors, duration (mean and median of per-task values, delta % = (b - a) / a), the share of runs with <= 2 haya calls, a
// bootstrap 95% CI (fixed seed, 2000 resamples over tasks) for the paired mean delta of cost and turns, and the 5 biggest
// per-task movers each way. Then the Go verdict (evals/README.md "Go / no-go"): accuracy non-inferior (b >= a minus one task per
// tier) and cost or turns >= 20% lower.
import { existsSync, readFileSync, statSync, writeFileSync, mkdirSync } from "node:fs";
import { join } from "node:path";

type R = Record<string, any>;
const METRICS: { key: string; label: string; get: (r: R) => number | null }[] = [
  { key: "acc", label: "accuracy (tasks right)", get: (r) => (r.correct ? 1 : 0) },
  { key: "cost", label: "cost USD", get: (r) => r.cost_usd ?? null },
  { key: "turns", label: "turns", get: (r) => r.turns ?? null },
  { key: "tokens", label: "total tokens", get: (r) => r.total_tokens ?? null },
  { key: "out", label: "output tokens", get: (r) => r.output_tokens ?? null },
  { key: "tools", label: "tool calls", get: (r) => r.tool_calls ?? null },
  { key: "errs", label: "tool errors", get: (r) => r.tool_errors ?? null },
  { key: "secs", label: "duration s", get: (r) => (r.duration_ms == null ? null : r.duration_ms / 1000) },
];

export const mean = (xs: number[]) => (xs.length ? xs.reduce((a, b) => a + b, 0) / xs.length : NaN);
export function median(xs: number[]) {
  if (!xs.length) return NaN;
  const s = [...xs].sort((a, b) => a - b), m = s.length >> 1;
  return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2;
}
// mulberry32: small fixed-seed PRNG so the CI is reproducible
function rng(seed: number) {
  return () => {
    seed |= 0; seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
export function bootstrapCI(deltas: number[], resamples = 2000, seed = 12345): [number, number] {
  if (!deltas.length) return [NaN, NaN];
  const rand = rng(seed), n = deltas.length, means: number[] = [];
  for (let i = 0; i < resamples; i++) {
    let s = 0;
    for (let j = 0; j < n; j++) s += deltas[Math.floor(rand() * n)];
    means.push(s / n);
  }
  means.sort((a, b) => a - b);
  return [means[Math.floor(0.025 * resamples)], means[Math.min(resamples - 1, Math.floor(0.975 * resamples))]];
}

export function loadRows(p: string): R[] {
  const f = existsSync(p) && statSync(p).isDirectory() ? join(p, "results.jsonl") : p;
  if (!existsSync(f)) throw new Error(`not found: ${f}`);
  return readFileSync(f, "utf8").split("\n").filter((l) => l.trim()).map((l) => JSON.parse(l));
}

type Task = { task: string; tier: string; a: R[]; b: R[] };
function pair(rowsA: R[], rowsB: R[], armA: string, armB: string, tier?: string): Map<string, Task[]> {
  const byModel = new Map<string, Map<string, Task>>();
  const add = (rows: R[], arm: string, side: "a" | "b") => {
    for (const r of rows) {
      if (r.arm !== arm) continue;
      const t = r.tier ?? "easy";
      if (tier && t !== tier) continue;
      const m = r.model ?? "?";
      if (!byModel.has(m)) byModel.set(m, new Map());
      const mm = byModel.get(m)!;
      if (!mm.has(r.task)) mm.set(r.task, { task: r.task, tier: t, a: [], b: [] });
      mm.get(r.task)![side].push(r);
    }
  };
  add(rowsA, armA, "a"); add(rowsB, armB, "b");
  const out = new Map<string, Task[]>();
  for (const [m, mm] of byModel) out.set(m, [...mm.values()].filter((t) => t.a.length && t.b.length).sort((x, y) => x.task.localeCompare(y.task)));
  return out;
}

const taskVal = (rs: R[], get: (r: R) => number | null) => { const v = rs.map(get).filter((x): x is number => x != null); return v.length ? mean(v) : null; };
const f = (x: number, d = 2) => (Number.isFinite(x) ? x.toFixed(d) : "n/a");
const dpct = (a: number, b: number) => (a ? `${((b - a) / a * 100 >= 0 ? "+" : "")}${((b - a) / a * 100).toFixed(1)}%` : "n/a");

export type Stat = { key: string; a: number[]; b: number[]; names: string[] };
export function statsFor(tasks: Task[]): Stat[] {
  return METRICS.map((m) => {
    const names: string[] = [], a: number[] = [], b: number[] = [];
    for (const t of tasks) {
      const va = taskVal(t.a, m.get), vb = taskVal(t.b, m.get);
      if (va == null || vb == null) continue;
      names.push(t.task); a.push(va); b.push(vb);
    }
    return { key: m.key, a, b, names };
  });
}

export type Verdict = { accOk: boolean; costDrop: number; turnsDrop: number; go: boolean; perTier: { tier: string; a: number; b: number; ok: boolean }[] };
export function verdict(tasks: Task[], stats: Stat[]): Verdict {
  const tiers = [...new Set(tasks.map((t) => t.tier))].sort();
  const perTier = tiers.map((tier) => {
    const ts = tasks.filter((t) => t.tier === tier);
    const a = ts.reduce((s, t) => s + (taskVal(t.a, (r) => (r.correct ? 1 : 0)) ?? 0), 0);
    const b = ts.reduce((s, t) => s + (taskVal(t.b, (r) => (r.correct ? 1 : 0)) ?? 0), 0);
    return { tier, a, b, ok: b >= a - 1 - 1e-9 };
  });
  const drop = (k: string) => { const s = stats.find((x) => x.key === k)!; const ma = mean(s.a), mb = mean(s.b); return ma ? (ma - mb) / ma : NaN; };
  const costDrop = drop("cost"), turnsDrop = drop("turns");
  const accOk = perTier.every((t) => t.ok);
  return { accOk, costDrop, turnsDrop, perTier, go: accOk && (costDrop >= 0.2 || turnsDrop >= 0.2) };
}

function report(rowsA: R[], rowsB: R[], armA: string, armB: string, tier?: string): string {
  const L: string[] = [];
  const paired = pair(rowsA, rowsB, armA, armB, tier);
  L.push(`# ${armA} (a) vs ${armB} (b)${tier ? `, tier ${tier}` : ""}`, "", "Per-task values are the mean over repeats; only tasks present on both sides. delta % = (b - a) / a.", "");
  if (!paired.size) L.push("No rows for those arms.");
  for (const [model, tasks] of paired) {
    L.push(`## Model ${model}: ${tasks.length} paired task(s)`, "");
    const groups: [string, Task[]][] = [...new Set(tasks.map((t) => t.tier))].sort().map((t) => [`tier ${t}`, tasks.filter((x) => x.tier === t)] as [string, Task[]]);
    if (groups.length > 1) groups.push(["all tiers", tasks]);
    for (const [gname, ts] of groups) {
      const st = statsFor(ts);
      L.push(`### ${model}, ${gname} (${ts.length} tasks)`, "", `| metric | ${armA} mean | ${armB} mean | delta % | ${armA} median | ${armB} median | 95% CI of mean delta (b - a) |`, "| --- | ---: | ---: | ---: | ---: | ---: | --- |");
      for (const m of METRICS) {
        const s = st.find((x) => x.key === m.key)!;
        const sum = m.key === "acc";
        const ma = mean(s.a), mb = mean(s.b);
        let ci = "";
        if (m.key === "cost" || m.key === "turns") { const [lo, hi] = bootstrapCI(s.a.map((x, i) => s.b[i] - x)); ci = `[${f(lo, 3)}, ${f(hi, 3)}]`; }
        L.push(`| ${m.label} | ${sum ? f(s.a.reduce((x, y) => x + y, 0), 1) + ` / ${s.a.length}` : f(ma, m.key === "cost" ? 4 : 2)} | ${sum ? f(s.b.reduce((x, y) => x + y, 0), 1) + ` / ${s.b.length}` : f(mb, m.key === "cost" ? 4 : 2)} | ${dpct(ma, mb)} | ${sum ? "" : f(median(s.a), m.key === "cost" ? 4 : 2)} | ${sum ? "" : f(median(s.b), m.key === "cost" ? 4 : 2)} | ${ci} |`);
      }
      const share = (side: "a" | "b") => { const rs = ts.flatMap((t) => t[side]); return rs.length ? rs.filter((r) => (r.haya_calls ?? 0) <= 2).length / rs.length : NaN; };
      L.push("", `Runs with <= 2 haya calls: ${armA} ${f(share("a") * 100, 1)}%, ${armB} ${f(share("b") * 100, 1)}%.`, "");
    }
    // movers over all paired tasks of this model
    const st = statsFor(tasks);
    for (const key of ["cost", "turns"]) {
      const s = st.find((x) => x.key === key)!;
      const d = s.names.map((n, i) => ({ n, a: s.a[i], b: s.b[i], d: s.b[i] - s.a[i] }));
      const fmt = (x: typeof d[number]) => `${x.n}: ${f(x.a, key === "cost" ? 4 : 1)} -> ${f(x.b, key === "cost" ? 4 : 1)} (${x.d >= 0 ? "+" : ""}${f(x.d, key === "cost" ? 4 : 1)})`;
      L.push(`Biggest ${key} movers (${model}):`, `- ${armB} cheaper: ${[...d].sort((x, y) => x.d - y.d).filter((x) => x.d < 0).slice(0, 5).map(fmt).join("; ") || "none"}`,
        `- ${armB} dearer: ${[...d].sort((x, y) => y.d - x.d).filter((x) => x.d > 0).slice(0, 5).map(fmt).join("; ") || "none"}`, "");
    }
    const acc = st.find((x) => x.key === "acc")!;
    const ad = acc.names.map((n, i) => ({ n, d: acc.b[i] - acc.a[i] })).filter((x) => Math.abs(x.d) > 1e-9);
    L.push(`Accuracy movers (${model}): ${armB} better on ${ad.filter((x) => x.d > 0).map((x) => x.n).join(", ") || "none"}; worse on ${ad.filter((x) => x.d < 0).map((x) => x.n).join(", ") || "none"}`, "");
    const v = verdict(tasks, st);
    L.push(`### Go / no-go (${model})`, "",
      ...v.perTier.map((t) => `- accuracy tier ${t.tier}: ${armA} ${f(t.a, 1)} vs ${armB} ${f(t.b, 1)} tasks right: ${t.ok ? "non-inferior" : "WORSE by more than one task"}`),
      `- ${armB} vs ${armA}: cost ${f(Math.abs(v.costDrop) * 100, 1)}% ${v.costDrop >= 0 ? "lower" : "higher"}, turns ${f(Math.abs(v.turnsDrop) * 100, 1)}% ${v.turnsDrop >= 0 ? "lower" : "higher"} (bar: >= 20% lower on one)`,
      `- verdict: **${v.go ? "GO" : "NO-GO"}**`, "");
  }
  return L.join("\n");
}

// ------------------------------------------------------------------ selftest
function selftest(): number {
  let failed = 0, n = 0;
  const ck = (name: string, ok: boolean, info = "") => { n++; if (!ok) failed++; console.log(`${ok ? "ok  " : "FAIL"} ${name} ${info}`); };
  ck("median odd/even", median([3, 1, 2]) === 2 && median([1, 2, 3, 4]) === 2.5);
  const c1 = bootstrapCI([1, 2, 3, 4, 5]), c2 = bootstrapCI([1, 2, 3, 4, 5]);
  ck("bootstrap is deterministic and brackets the mean", c1[0] === c2[0] && c1[1] === c2[1] && c1[0] <= 3 && c1[1] >= 3, JSON.stringify(c1));
  const mk = (arm: string, task: string, tier: string, correct: boolean, cost: number, turns: number, haya: number, rep = 1): R =>
    ({ arm, task, tier, repeat: rep, model: "m", correct, cost_usd: cost, turns, total_tokens: cost * 1e5, output_tokens: 100, tool_calls: turns, tool_errors: 0, duration_ms: turns * 1000, haya_calls: haya });
  const a: R[] = [], b: R[] = [];
  for (let i = 1; i <= 10; i++) {
    const id = `T${i}`;
    a.push(mk("cli", id, "hard", true, 1, 10, 3), mk("cli", id, "hard", i > 1, 1, 10, 3, 2));
    b.push(mk("mcp", id, "hard", true, 0.6, 5, i <= 6 ? 2 : 3), mk("mcp", id, "hard", true, 0.8, 6, 1, 2));
  }
  a.push(mk("cli", "ONLY_A", "hard", true, 1, 1, 1)); // unpaired: ignored
  const rep = report(a, b, "cli", "mcp", "hard");
  const tasks = pair(a, b, "cli", "mcp").get("m")!;
  const v = verdict(tasks, statsFor(tasks));
  ck("pairs by task, drops unpaired", tasks.length === 10);
  ck("cost drop 30%", Math.abs(v.costDrop - 0.3) < 1e-9, String(v.costDrop));
  ck("turns drop 45%", Math.abs(v.turnsDrop - 0.45) < 1e-9);
  ck("accuracy non-inferior (mcp better)", v.accOk && v.perTier[0].a === 9.5 && v.perTier[0].b === 10);
  ck("verdict GO", v.go && rep.includes("verdict: **GO**"));
  ck("share <=2 haya calls in report", rep.includes("cli 0.0%, mcp 100.0%") === false && rep.includes("Runs with <= 2 haya calls"));
  // no-go: accuracy two tasks worse
  const b2 = b.map((r) => (r.task === "T2" || r.task === "T3" ? { ...r, correct: false } : r));
  const t2 = pair(a, b2, "cli", "mcp").get("m")!, v2 = verdict(t2, statsFor(t2));
  ck("two tasks worse -> not non-inferior, NO-GO", !v2.accOk && !v2.go);
  // no-go: not cheaper
  const b3 = b.map((r) => ({ ...r, cost_usd: 0.95, turns: 9 }));
  const t3 = pair(a, b3, "cli", "mcp").get("m")!, v3 = verdict(t3, statsFor(t3));
  ck("cost and turns < 20% lower -> NO-GO", v3.accOk && !v3.go);
  ck("tier filter", pair(a, b, "cli", "mcp", "easy").size === 0);
  console.log(failed ? `${failed} of ${n} case(s) FAILED` : `all ${n} cases ok`);
  return failed ? 1 : 0;
}

if (import.meta.main) {
  const argv = process.argv.slice(2), pos: string[] = [], flags: Record<string, string> = {};
  for (let i = 0; i < argv.length; i++) {
    if (argv[i] === "--selftest") process.exit(selftest());
    else if (argv[i].startsWith("--")) flags[argv[i].slice(2)] = argv[++i];
    else pos.push(argv[i]);
  }
  if (pos.length !== 2) { console.error("usage: bun evals/compare.ts <results-a.jsonl|dir> <results-b.jsonl|dir> [--a cli] [--b mcp] [--tier hard]\n       bun evals/compare.ts --selftest"); process.exit(2); }
  console.log(report(loadRows(pos[0]), loadRows(pos[1]), flags.a ?? "cli", flags.b ?? "mcp", flags.tier));
}
