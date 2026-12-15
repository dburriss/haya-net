// Checks that the code metrics in describe/ add up (ADR038, ADR039). The values are measured by `describe --metrics` over evals/sample-data
// (generate-describe.sh), so this guards the generator and the tool: run `bun examples/org-explorer/check-metrics.ts` after regenerating.
//   - every app has `metrics`; `types >= annotatedTypes`, `lloc >= annotatedLloc`, `loc >= lloc`, `maxCc <= cc`, `maxCogC <= cogc`
//   - an app with components (describe --detail members): the classes' lines and complexity fit inside the app's annotated figures
//   - an app with `shared`: `metrics` is its `own` plus the shared types it reaches (sums add, maxima take the worst)
//   - a shared type is not also unplaced
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

type M = { loc: number; lloc: number; cc: number; cogc: number; methods: number; maxCc: number; maxCogC: number };
type T = M & { types: number; annotatedTypes: number; annotatedLloc: number };
type Shared = { own: T; types: { name: string; source: string; annotated?: boolean; metrics: M }[]; unplaced: { name: string; source: string; metrics: M }[] };
type App = { app?: { name: string; system: string }; metrics?: T; shared?: Shared; components?: { name: string; metrics?: M }[] };

const dir = join(import.meta.dir, "describe");
const problems: string[] = [];
const expect = (ok: boolean, what: string) => { if (!ok) problems.push(what); };

for (const file of readdirSync(dir).sort()) {
  const text = readFileSync(join(dir, file), "utf8");
  const doc = (file.endsWith(".json") ? JSON.parse(text) : Bun.YAML.parse(text)) as { apps: App[]; version: string };
  expect(doc.version === "0.15" || doc.version === "0.16", `${file}: version is ${doc.version}, expected 0.15 or 0.16`);
  for (const a of doc.apps) {
    const name = `${file}: ${a.app?.name}`;
    const m = a.metrics;
    if (!m) { problems.push(`${name}: no metrics`); continue; }
    expect(m.types >= m.annotatedTypes && m.lloc >= m.annotatedLloc && m.loc >= m.lloc, `${name}: types, lines or annotated figures do not nest`);
    expect(m.maxCc <= m.cc && m.maxCogC <= m.cogc, `${name}: a worst method is above the sum`);
    const classes = (a.components ?? []).filter((c) => c.metrics);
    if (classes.length > 0) {
      const sum = (k: keyof M) => classes.reduce((s, c) => s + c.metrics![k], 0);
      expect(classes.length <= m.annotatedTypes, `${name}: more measured classes than annotated types`);
      expect(sum("lloc") <= m.annotatedLloc, `${name}: the classes' lloc (${sum("lloc")}) is above annotatedLloc (${m.annotatedLloc})`);
      expect(sum("cc") <= m.cc && sum("cogc") <= m.cogc && sum("methods") <= m.methods, `${name}: the classes' complexity is above the app's`);
      expect(Math.max(...classes.map((c) => c.metrics!.maxCc)) <= m.maxCc, `${name}: a class has a worse method than the app`);
    }
    const s = a.shared;
    if (s) {
      const sumShared = (k: keyof M) => s.types.reduce((x, t) => x + t.metrics[k], 0);
      for (const k of ["loc", "lloc", "cc", "cogc", "methods"] as const) expect(m[k] === s.own[k] + sumShared(k), `${name}: ${k} is not own + shared`);
      expect(m.types === s.own.types + s.types.length, `${name}: types is not own + shared`);
      expect(m.annotatedTypes === s.own.annotatedTypes + s.types.filter((t) => t.annotated).length, `${name}: annotatedTypes is not own + shared`);
      expect(m.maxCc === Math.max(s.own.maxCc, ...s.types.map((t) => t.metrics.maxCc)), `${name}: maxCc is not the worst of own and shared`);
      expect(m.maxCogC === Math.max(s.own.maxCogC, ...s.types.map((t) => t.metrics.maxCogC)), `${name}: maxCogC is not the worst of own and shared`);
      const placed = new Set(s.types.map((t) => `${t.source}|${t.name}`));
      for (const u of s.unplaced) expect(!placed.has(`${u.source}|${u.name}`), `${name}: ${u.name} is shared and unplaced`);
    }
  }
}
if (problems.length > 0) { console.error(problems.join("\n")); process.exit(1); }
console.log("org-explorer metrics add up");
