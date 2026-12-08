#!/usr/bin/env bun
// Independent computation of the blast radius from examples/org-explorer/describe/*, with no Haya code: used by
// `run.ts --validate` to cross-check the expected answers of the blast tasks (S17-S22 dependency reading, S23+ event-chain
// reading) against `haya query impact [--through-events]`. Run directly to print every app's radius in both readings.
import { existsSync, readdirSync, readFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";

const DESCRIBE = join(resolve(dirname(import.meta.path), ".."), "examples/org-explorer/describe");

// The eval data has no `Interaction` (ADR030), so this check keeps its own text heuristic, the one `Index.isPublish` in Haya.Core
// used until ADR030 removed it: a collaborator's data description that reads as publishing. `haya app impact --through-events` no
// longer reads text, so on this data it follows no events until the sample data is annotated with `Interaction`.
export const isPublish = (text: string) =>
  /\b(publish(es|ed|ing)?|produc(e|es|ed|ing)|emit(s|ted|ting)?|announc(e|es|ed|ing)|sends? events?|writes? to (the )?topic)\b/i.test(text ?? "");

export type Org = {
  owner: Map<string, string>;
  queues: Set<string>;
  dependents: Map<string, Set<string>>; // callee -> callers
  producers: Map<string, Set<string>>; // queue -> apps that publish to it
  consumers: Map<string, Set<string>>; // queue -> apps that consume from it
  system: Map<string, string>; // app -> app.system
  lifecycle: Map<string, string>; // app -> app.lifecycle
  externals: Map<string, Set<string>>; // app -> systems of its non-Internal collaborators
};

export function loadOrg(): Org {
  const org: Org = { owner: new Map(), queues: new Set(), dependents: new Map(), producers: new Map(), consumers: new Map(), system: new Map(), lifecycle: new Map(), externals: new Map() };
  const apps: any[] = [];
  for (const f of readdirSync(DESCRIBE).sort()) {
    const text = readFileSync(join(DESCRIBE, f), "utf8");
    const doc = f.endsWith(".json") ? JSON.parse(text) : (Bun as any).YAML.parse(text);
    apps.push(...(doc.apps ?? []));
  }
  for (const a of apps) {
    org.owner.set(a.app.name, a.app.owner);
    if (a.app.kind === "Queue") org.queues.add(a.app.name);
    if (a.app.system) org.system.set(a.app.name, a.app.system);
    if (a.app.lifecycle) org.lifecycle.set(a.app.name, a.app.lifecycle);
  }
  const put = (m: Map<string, Set<string>>, k: string, v: string) => { if (!m.has(k)) m.set(k, new Set()); m.get(k)!.add(v); };
  for (const a of apps) {
    const n = a.app.name;
    for (const c of a.collaborators ?? []) {
      if (c.relationship !== "Internal" && c.system) put(org.externals, n, c.system);
      if (!c.name || c.kind === "Person") continue;
      // Upstream: the other app calls this one; Downstream: this one calls the other
      const [caller, callee] = c.direction === "Upstream" ? [c.name, n] : [n, c.name];
      put(org.dependents, callee, caller);
      const queue = org.queues.has(callee) ? callee : org.queues.has(caller) ? caller : undefined;
      if (queue) put(isPublish(c.dataDescription) ? org.producers : org.consumers, queue, queue === callee ? caller : callee);
    }
  }
  return org;
}

/** Apps affected when `root` goes down: who depends on it directly or transitively; with `throughEvents`, also the
 *  consumers of any queue an affected app (or the root) publishes to, and what depends on them. The root is excluded. */
export function blast(org: Org, root: string, opts: { throughEvents: boolean }) {
  const seen = new Set<string>([root]);
  const stack = [root];
  while (stack.length) {
    const x = stack.pop()!;
    const next = [...(org.dependents.get(x) ?? [])];
    if (opts.throughEvents) for (const [q, ps] of org.producers) if (ps.has(x)) next.push(...(org.consumers.get(q) ?? []));
    for (const d of next) if (!seen.has(d)) { seen.add(d); stack.push(d); }
  }
  seen.delete(root);
  const apps = [...seen].sort();
  const teams = [...new Set(apps.map((a) => org.owner.get(a) ?? "(unknown)"))].sort();
  return { apps, teams };
}

/** Apps that directly depend on `app` (call it, or publish to / read from it). */
export const callers = (org: Org, app: string): string[] => [...(org.dependents.get(app) ?? [])].sort();

/** Apps that consume from `queue`. */
export const consumersOf = (org: Org, queue: string): string[] => [...(org.consumers.get(queue) ?? [])].sort();

export const systemOf = (org: Org, app: string): string | undefined => org.system.get(app);

export const lifecycleOf = (org: Org, app: string): string | undefined => org.lifecycle.get(app);

export const appsWithLifecycle = (org: Org, value: string): string[] =>
  [...org.lifecycle].filter(([, l]) => l.toLowerCase() === value.toLowerCase()).map(([a]) => a).sort();

export type FactRow = { id: string; question: string; answer: string; file: string; line?: number; classMember: string };

const SAMPLE = join(resolve(dirname(import.meta.path), ".."), "evals/sample-data");

/** System folder (e.g. Ordering) whose FACTS.md holds the fact `id` (e.g. ORD-06). */
export function systemOfFact(id: string): string | undefined {
  return systemFolders().find((s) => factRows(s).some((r) => r.id === id));
}

/** The planted fact `id` from its system's FACTS.md table, or undefined if no system has it. */
export function factRow(id: string): FactRow | undefined {
  for (const s of systemFolders()) {
    const row = factRows(s).find((r) => r.id === id);
    if (row) return row;
  }
  return undefined;
}

function systemFolders(): string[] {
  return readdirSync(SAMPLE).filter((d) => existsSync(join(SAMPLE, d, "FACTS.md"))).sort();
}

// Rows of a system's FACTS.md table: | id | question | answer | file:line | class.member |
function factRows(system: string): FactRow[] {
  const rows: FactRow[] = [];
  for (const line of readFileSync(join(SAMPLE, system, "FACTS.md"), "utf8").split("\n")) {
    if (!/^\| [A-Z]{3}-\d{2} \|/.test(line)) continue;
    const cells = line.split("|").slice(1, -1).map((c) => c.trim());
    const [id, question, answer, loc] = cells;
    const colon = loc.indexOf(":"); // file:line, optionally followed by "(...)" with more lines
    const num = colon < 0 ? null : loc.slice(colon + 1).match(/\d+/);
    rows.push({ id, question, answer, file: colon < 0 ? loc : loc.slice(0, colon), ...(num ? { line: Number(num[0]) } : {}), classMember: cells[cells.length - 1] });
  }
  return rows;
}

if (import.meta.main) {
  const org = loadOrg();
  for (const q of org.queues) console.log(`${q}: producers [${[...(org.producers.get(q) ?? [])]}] consumers [${[...(org.consumers.get(q) ?? [])]}]`);
  for (const root of [...org.owner.keys()].sort()) {
    const d = blast(org, root, { throughEvents: false }), e = blast(org, root, { throughEvents: true });
    const differs = d.apps.join() !== e.apps.join();
    console.log(`${differs ? "DIFF" : "    "} ${root}: deps ${d.apps.length}/${d.teams.length}, events ${e.apps.length}/${e.teams.length}${differs ? `  +[${e.apps.filter((a) => !d.apps.includes(a))}]` : ""}`);
  }
}
