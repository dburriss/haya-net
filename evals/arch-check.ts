#!/usr/bin/env bun
// Independent ground truth for the architecture tasks in tasks-arch-medium.yaml and tasks-arch-hard.yaml.
// Reads examples/org-explorer/describe/* only (no Haya code; same approach as blast-check.ts) and recomputes the expected
// answer of every task from the definition in its prompt.
//   bun evals/arch-check.ts              print the computed answer of every task
//   bun evals/arch-check.ts --validate   compare with `expect` in the yaml files; exit 1 on any mismatch
//   bun evals/arch-check.ts --validate --from-cache <dir>
//                                        the same, but the graph is read from a `haya cache build` directory
//                                        (<dir>/index.json, the `describe` apps that `haya find/app/...` answer from), not
//                                        from the describe files. Proves every answer is derivable from the data Haya holds.
//
// Model: the 50 apps are the entries of the app block (name). A "dependency" is a collaborator with a name that is itself one
// of the 50 apps: direction Downstream = this app depends on the other, Upstream = the other depends on this one, except that a
// collaborator with an `interaction` (Publishes, Consumes; ADR030) always means this app depends on the other (the broker): the
// consumer's `Upstream` there is the flow of the data, not who calls whom. Persons
// (kind Person) and external vendors (relationship External) are never apps. Collaborators that name an app which has no
// entry of its own (TaxEngine, LegacyErp) are not apps and are ignored everywhere; no task has an answer that depends on them.
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";

const ROOT = resolve(dirname(import.meta.path), "..");
const DESCRIBE = join(ROOT, "examples/org-explorer/describe");

type App = { name: string; system: string; owner: string; kind: string; tier: string; lifecycle: string; tech: string };
const apps = new Map<string, App>();
const deps = new Map<string, Set<string>>(); // app -> apps it depends on
const rdeps = new Map<string, Set<string>>(); // app -> apps that depend on it
const consumes = new Map<string, Set<string>>(); // app -> queues it consumes from (`interaction: Consumes`)
const persons = new Map<string, Set<string>>(); // app -> users (people, agents, mobile apps) that use it
// ADR027: a user has `user: true`; describe files written before that mark a person with `kind: Person`
const isUser = (c: any): boolean => c.user === true || c.kind === "Person";

{
  const docs: any[] = [];
  const ci = process.argv.indexOf("--from-cache");
  if (ci >= 0) {
    const dir = process.argv[ci + 1];
    if (!dir) throw new Error("--from-cache needs a cache directory");
    docs.push(...(JSON.parse(readFileSync(join(resolve(dir), "index.json"), "utf8")).describe?.apps ?? []));
    if (docs.length === 0) throw new Error(`no apps in ${dir}/index.json`);
  } else
  for (const f of readdirSync(DESCRIBE).sort()) {
    const text = readFileSync(join(DESCRIBE, f), "utf8");
    docs.push(...((f.endsWith(".json") ? JSON.parse(text) : (Bun as any).YAML.parse(text)).apps ?? []));
  }
  for (const a of docs) {
    const m = a.app;
    apps.set(m.name, { name: m.name, system: m.system, owner: m.owner, kind: m.kind, tier: String(m.tier), lifecycle: m.lifecycle, tech: m.tech });
  }
  // DANGLING_AS_APPS=1: also treat collaborators that have no entry of their own (TaxEngine, LegacyErp) as apps, with no owner,
  // tier, kind or lifecycle. Used only to find the tasks whose answer changes, i.e. whose prompt must say they are not apps.
  if (process.env.DANGLING_AS_APPS)
    for (const a of docs) for (const c of a.collaborators ?? [])
      if (!isUser(c) && c.name && !apps.has(c.name))
        apps.set(c.name, { name: c.name, system: c.system ?? "", owner: "", kind: "", tier: "", lifecycle: "", tech: "" });
  const put = (m: Map<string, Set<string>>, k: string, v: string) => { if (!m.has(k)) m.set(k, new Set()); m.get(k)!.add(v); };
  for (const a of docs) {
    const n = a.app.name;
    for (const c of a.collaborators ?? []) {
      if (isUser(c)) { put(persons, n, c.name); continue; }
      if (!c.name || !apps.has(c.name)) continue;
      const [from, to] = c.direction === "Upstream" && !c.interaction ? [c.name, n] : [n, c.name];
      put(deps, from, to);
      put(rdeps, to, from);
      if (apps.get(to)!.kind === "Queue" && c.interaction === "Consumes") put(consumes, from, to);
    }
  }
}

const names = [...apps.keys()].sort();
const A = (n: string) => apps.get(n)!;
const out = (n: string) => [...(deps.get(n) ?? [])];
const inn = (n: string) => [...(rdeps.get(n) ?? [])];
const sorted = (xs: Iterable<string>) => [...new Set(xs)].sort();
const closure = (start: string, next: (n: string) => string[]) => {
  const seen = new Set<string>(); const st = [start];
  while (st.length) for (const y of next(st.pop()!)) if (!seen.has(y) && y !== start) { seen.add(y); st.push(y); }
  return seen;
};
/** All simple paths from a to b along dependency edges. */
const paths = (a: string, b: string): string[][] => {
  const res: string[][] = [];
  const go = (n: string, p: string[]) => { if (n === b) { res.push(p); return; } for (const y of out(n)) if (!p.includes(y)) go(y, [...p, y]); };
  go(a, [a]);
  return res;
};

type Answer = { apps: string[] } | { count: number } | { value: string } | { chain: string[] } | { app: string; team: string };
const solvers: Record<string, () => Answer> = {
  // ---- medium
  // apps outside the Catalog system that directly depend on an app of the Catalog system
  M01: () => ({ apps: sorted(names.filter((n) => A(n).system !== "Catalog" && out(n).some((d) => A(d).system === "Catalog"))) }),
  // number of tier-1 apps of kind Database
  M02: () => ({ count: names.filter((n) => A(n).tier === "1" && A(n).kind === "Database").length }),
  // apps with a direct dependency on a Queue app AND on a Database app
  M03: () => ({ apps: names.filter((n) => out(n).some((d) => A(d).kind === "Queue") && out(n).some((d) => A(d).kind === "Database")) }),
  // apps with a person as a direct user
  M04: () => ({ apps: names.filter((n) => persons.has(n)) }),
  // shortest dependency path MobileBff -> StockDb (must be unique)
  M05: () => { const ps = paths("MobileBff", "StockDb"); const min = Math.min(...ps.map((p) => p.length)); const best = ps.filter((p) => p.length === min); if (best.length !== 1) throw new Error("shortest path not unique"); return { chain: best[0] }; },
  // Catalog team apps whose lifecycle is not production
  M06: () => ({ count: names.filter((n) => A(n).owner === "Catalog team" && A(n).lifecycle !== "production").length }),
  // apps that read from a queue and are themselves depended on by another app
  M07: () => ({ apps: names.filter((n) => consumes.has(n) && inn(n).length > 0) }),
  // the experimental app that a tier-2 app depends on
  M08: () => { const c = names.filter((n) => A(n).lifecycle === "experimental" && inn(n).some((d) => A(d).tier === "2")); if (c.length !== 1) throw new Error("not unique"); return { app: c[0], team: A(c[0]).owner }; },
  // ---- hard
  // apps nothing depends on
  H01: () => ({ apps: names.filter((n) => inn(n).length === 0) }),
  // apps that depend on no other app and are not Database or Queue kind
  H02: () => ({ apps: names.filter((n) => out(n).length === 0 && !["Database", "Queue"].includes(A(n).kind)) }),
  // everything PickingApp depends on, directly or transitively
  H03: () => ({ apps: sorted(closure("PickingApp", out)) }),
  // apps (not the ends) on every dependency path WebShop -> LedgerDb
  H04: () => ({ apps: chokepoints("WebShop", "LedgerDb") }),
  // the single app on every path WebShop -> PricingRules
  H05: () => { const c = chokepoints("WebShop", "PricingRules"); if (c.length !== 1) throw new Error("not unique"); return { value: c[0] }; },
  // production apps of tier 1 or 2, kind Api, Service or Worker, owned by neither Billing team nor Catalog team
  H06: () => ({ count: names.filter((n) => A(n).lifecycle === "production" && ["1", "2"].includes(A(n).tier) && ["Api", "Service", "Worker"].includes(A(n).kind) && !["Billing team", "Catalog team"].includes(A(n).owner)).length }),
  // apps all of whose dependencies are Database kind (at least one dependency)
  H07: () => ({ apps: names.filter((n) => out(n).length > 0 && out(n).every((d) => A(d).kind === "Database")) }),
  // the system whose apps are depended on by apps from the most other systems
  H08: () => {
    const score = new Map<string, Set<string>>();
    for (const n of names) for (const d of out(n)) if (A(d).system !== A(n).system) { if (!score.has(A(d).system)) score.set(A(d).system, new Set()); score.get(A(d).system)!.add(A(n).system); }
    const r = [...score].map(([s, v]) => [s, v.size] as const).sort((x, y) => y[1] - x[1]);
    if (r[0][1] === r[1][1]) throw new Error("tie");
    return { value: r[0][0] };
  },
  // number of apps on the longest dependency chain
  H09: () => ({ count: Math.max(...names.flatMap((a) => names.flatMap((b) => (a === b ? [] : paths(a, b).map((p) => p.length))))) }),
  // apps that directly or transitively depend on at least 2 different Database apps
  H10: () => ({ apps: names.filter((n) => [...closure(n, out)].filter((d) => A(d).kind === "Database").length >= 2) }),
  // number of dependency links (caller, callee) between two apps owned by different teams
  H11: () => ({ count: names.reduce((s, n) => s + out(n).filter((d) => A(d).owner !== A(n).owner).length, 0) }),
  // number of ordered pairs of different systems (X, Y) where some app of X directly depends on some app of Y
  H12: () => ({ count: new Set(names.flatMap((n) => out(n).filter((d) => A(d).system !== A(n).system).map((d) => `${A(n).system}>${A(d).system}`))).size }),
  // production apps of tier 1 or 2 with no Database among everything they depend on, directly or transitively
  H13: () => ({ apps: names.filter((n) => A(n).lifecycle === "production" && ["1", "2"].includes(A(n).tier) && ![...closure(n, out)].some((d) => A(d).kind === "Database")) }),
  // apps (not the two starts) lying on at least one dependency path from WebShop or MobileBff to a Database app
  H14: () => ({ apps: sorted(["WebShop", "MobileBff"].flatMap((s) => names.filter((d) => A(d).kind === "Database").flatMap((d) => paths(s, d).flatMap((p) => p.slice(1))))) }),
  // apps depended on, directly or transitively, by apps owned by at least two other teams
  H15: () => ({ apps: names.filter((n) => new Set([...closure(n, inn)].map((x) => A(x).owner).filter((o) => o !== A(n).owner)).size >= 2) }),
  // apps that depend on at least one app and whose every direct dependent is owned by another team (at least one dependent)
  H16: () => ({ apps: names.filter((n) => out(n).length > 0 && inn(n).length > 0 && inn(n).every((x) => A(x).owner !== A(n).owner)) }),
  // number of (app, app it depends on directly or transitively) pairs
  H17: () => ({ count: names.reduce((s, n) => s + closure(n, out).size, 0) }),
  // direct links to a tier-1 app of kind other than Database and Queue, owned by a different team than the caller
  H18: () => ({ count: names.reduce((s, n) => s + out(n).filter((d) => A(d).tier === "1" && !["Database", "Queue"].includes(A(d).kind) && A(d).owner !== A(n).owner).length, 0) }),
  // (production tier-1 app, Database app it depends on directly or transitively) pairs
  H19: () => ({ count: names.filter((n) => A(n).tier === "1" && A(n).lifecycle === "production").reduce((s, n) => s + [...closure(n, out)].filter((d) => A(d).kind === "Database").length, 0) }),
  // team that receives the most direct links from apps owned by other teams
  H20: () => {
    const teams = [...new Set(names.map((n) => A(n).owner))];
    const r = teams.map((t) => [t, names.reduce((s, n) => s + out(n).filter((d) => A(d).owner === t && A(n).owner !== t).length, 0)] as const).sort((x, y) => y[1] - x[1]);
    if (r[0][1] === r[1][1]) throw new Error("tie");
    return { value: r[0][0] };
  },
  // longest chain with no Database or Queue app on it; ties: alphabetically first sequence
  H21: () => {
    const ok = (x: string) => !["Database", "Queue"].includes(A(x).kind);
    const all = names.flatMap((a) => names.flatMap((b) => (a === b ? [] : paths(a, b).filter((p) => p.every(ok)))));
    const max = Math.max(...all.map((p) => p.length));
    const best = all.filter((p) => p.length === max).sort((p, q) => p.join(">").localeCompare(q.join(">")));
    if (best.length < 2) throw new Error("no tie to break");
    return { chain: best[0] };
  },
  // app with the most production tier-1 apps depending on it, directly or transitively (unique)
  H22: () => {
    const r = names.map((n) => [n, [...closure(n, inn)].filter((x) => A(x).tier === "1" && A(x).lifecycle === "production").length] as const).sort((x, y) => y[1] - x[1]);
    if (r[0][1] === r[1][1]) throw new Error("tie");
    return { app: r[0][0], team: A(r[0][0]).owner };
  },
  // ---- hard, wide answers, joins, set differences and conventions (H23-H32)
  // production apps that are neither Database nor Queue and have no non-production app anywhere in their transitive dependencies
  H23: () => ({ apps: names.filter((n) => A(n).lifecycle === "production" && !["Database", "Queue"].includes(A(n).kind) && ![...closure(n, out)].some((d) => A(d).lifecycle !== "production")) }),
  // apps (not WebShop or MobileBff) that exactly one of WebShop and MobileBff depends on, directly or transitively
  H24: () => { const w = closure("WebShop", out), m = closure("MobileBff", out); return { apps: sorted([...w, ...m].filter((x) => w.has(x) !== m.has(x) && x !== "WebShop" && x !== "MobileBff")) }; },
  // number of distinct apps, not of kind Queue, that at least one app of another system depends on directly
  H25: () => ({ count: names.filter((n) => A(n).kind !== "Queue" && inn(n).some((x) => A(x).system !== A(n).system)).length }),
  // tier 1 or 2 production apps, not Database or Queue, owned by a team that owns at least one non-production app
  H26: () => { const t = new Set(names.filter((n) => A(n).lifecycle !== "production").map((n) => A(n).owner)); return { apps: names.filter((n) => t.has(A(n).owner) && A(n).lifecycle === "production" && ["1", "2"].includes(A(n).tier) && !["Database", "Queue"].includes(A(n).kind)) }; },
  // number of ordered pairs of different systems (X, Y) where some app of X depends on some app of Y, directly or transitively
  H27: () => ({ count: new Set(names.flatMap((n) => [...closure(n, out)].filter((d) => A(d).system !== A(n).system).map((d) => `${A(n).system}>${A(d).system}`))).size }),
  // production apps, not Database, whose whole transitive dependency set is owned by their own team (apps with no dependencies qualify)
  H28: () => ({ apps: names.filter((n) => A(n).lifecycle === "production" && A(n).kind !== "Database" && [...closure(n, out)].every((d) => A(d).owner === A(n).owner)) }),
  // apps owned by neither Storefront nor Billing team that apps of the Storefront team depend on (directly or transitively) and no app of the Billing team does
  H29: () => {
    const reach = (t: string) => new Set(names.filter((n) => A(n).owner === t).flatMap((n) => [...closure(n, out)]));
    const s = reach("Storefront team"), b = reach("Billing team");
    return { apps: sorted([...s].filter((x) => !b.has(x) && A(x).owner !== "Storefront team" && A(x).owner !== "Billing team")) };
  },
  // team with most distinct production tier 1 or 2 apps of other teams that depend on its apps, directly or transitively (unique)
  H30: () => {
    const teams = [...new Set(names.map((n) => A(n).owner))];
    const r = teams.map((t) => [t, new Set(names.filter((n) => A(n).owner === t).flatMap((n) => [...closure(n, inn)].filter((x) => A(x).owner !== t && A(x).lifecycle === "production" && ["1", "2"].includes(A(x).tier)))).size] as const).sort((x, y) => y[1] - x[1]);
    if (r[0][1] === r[1][1]) throw new Error("tie");
    return { value: r[0][0] };
  },
  // production tier 1 apps, not Database, that both WebShop and MobileBff depend on (directly or transitively) and PickingApp does not
  H31: () => { const w = closure("WebShop", out), m = closure("MobileBff", out), p = closure("PickingApp", out); return { apps: names.filter((n) => w.has(n) && m.has(n) && !p.has(n) && A(n).lifecycle === "production" && A(n).tier === "1" && A(n).kind !== "Database") }; },
  // apps, not Database or Queue, that no app of another system depends on, directly or through other apps
  H32: () => ({ apps: names.filter((n) => !["Database", "Queue"].includes(A(n).kind) && ![...closure(n, inn)].some((x) => A(x).system !== A(n).system)) }),
};

function chokepoints(a: string, b: string): string[] {
  const ps = paths(a, b);
  return sorted(ps[0].slice(1, -1).filter((x) => ps.every((p) => p.includes(x))));
}

// ---------------------------------------------------------------- compare
const norm = (s: string) => s.trim().toLowerCase().replace(/ team$/, "");
const same = (x: string[], y: string[]) => x.length === y.length && sorted(x.map(norm)).join("|") === sorted(y.map(norm)).join("|");

function matches(exp: any, got: Answer): boolean {
  if ("apps" in got) return same(exp.apps ?? [], got.apps);
  if ("count" in got) return exp.count === got.count;
  if ("value" in got) return norm(String(exp.value)) === norm(got.value);
  if ("chain" in got) return (exp.chain ?? []).map(norm).join(">") === got.chain.map(norm).join(">");
  return norm(exp.app) === norm(got.app) && norm(exp.team) === norm(got.team);
}

if (process.argv.includes("--solve")) {
  for (const [id, f] of Object.entries(solvers)) { try { console.log(id, JSON.stringify(f())); } catch (e) { console.log(id, "ERROR", (e as Error).message); } }
  process.exit(0);
}
const files = ["tasks-arch-medium.yaml", "tasks-arch-hard.yaml"].map((f) => join(ROOT, "evals", f));
const validate = process.argv.includes("--validate");
let bad = 0;
const seen = new Set<string>();
for (const f of files) {
  let tasks: any[] = [];
  try { tasks = (Bun as any).YAML.parse(readFileSync(f, "utf8")) ?? []; } catch (e) { console.log(`cannot read ${f}: ${e}`); bad++; continue; }
  for (const t of tasks) {
    seen.add(t.id);
    const solve = solvers[t.id];
    if (!solve) { console.log(`FAIL ${t.id}: no solver`); bad++; continue; }
    let got: Answer;
    try { got = solve(); } catch (e) { console.log(`FAIL ${t.id}: ${(e as Error).message}`); bad++; continue; }
    const ok = matches(t.expect ?? {}, got);
    if (!ok) bad++;
    console.log(`${validate ? (ok ? "ok  " : "FAIL") : "    "} ${t.id} [${t.format}] ${JSON.stringify(got)}${ok ? "" : `  expected ${JSON.stringify(t.expect)}`}`);
  }
}
if (validate) {
  for (const id of Object.keys(solvers)) if (!seen.has(id)) { console.log(`FAIL ${id}: solver has no task in the yaml files`); bad++; }
  // Guard: collaborators with no entry of their own (TaxEngine, LegacyErp) show up in Haya as nodes. If counting them as apps
  // would change a task's answer, the prompt must say they are not apps; otherwise a careful reader may reasonably count them.
  if (!process.env.DANGLING_AS_APPS) {
    const solve = (env: Record<string, string>) => {
      const r = Bun.spawnSync(["bun", import.meta.path, "--solve", ...process.argv.includes("--from-cache") ? ["--from-cache", process.argv[process.argv.indexOf("--from-cache") + 1]] : []], { env: { ...(process.env as Record<string, string>), ...env }, stdout: "pipe", stderr: "pipe" });
      const m = new Map<string, string>();
      for (const l of r.stdout.toString().trim().split("\n")) { const i = l.indexOf(" "); if (i > 0) m.set(l.slice(0, i), l.slice(i + 1)); }
      return m;
    };
    const base = solve({}), dang = solve({ DANGLING_AS_APPS: "1" });
    for (const f of files) {
      let tasks: any[] = [];
      try { tasks = (Bun as any).YAML.parse(readFileSync(f, "utf8")) ?? []; } catch { continue; }
      for (const t of tasks) {
        if (base.get(t.id) === dang.get(t.id)) continue;
        if (!/TaxEngine|LegacyErp|legacy ERP/.test(String(t.prompt))) { console.log(`FAIL ${t.id}: the answer changes if TaxEngine and LegacyErp count as apps, but the prompt does not say they are not`); bad++; }
        else console.log(`ok   ${t.id}: prompt excludes TaxEngine and LegacyErp (answer would otherwise change)`);
      }
    }
  }
  console.log(bad === 0 ? `all ${seen.size} architecture tasks match the describe files` : `${bad} problem(s)`);
  process.exit(bad === 0 ? 0 : 1);
}
