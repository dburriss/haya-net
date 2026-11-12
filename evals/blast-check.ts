#!/usr/bin/env bun
// Independent computation of the blast radius from examples/org-explorer/describe/*, with no Haya code: used by
// `run.ts --validate` to cross-check the expected answers of the blast tasks (S17-S22 dependency reading, S23+ event-chain
// reading) against `haya query impact [--through-events]`. Run directly to print every app's radius in both readings.
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";

const DESCRIBE = join(resolve(dirname(import.meta.path), ".."), "examples/org-explorer/describe");

// Same rule as Index.isPublish in Haya.Core: a collaborator's data description that reads as publishing. The model has
// no publish/consume direction, so this is a text heuristic.
export const isPublish = (text: string) =>
  /\b(publish(es|ed|ing)?|produc(e|es|ed|ing)|emit(s|ted|ting)?|announc(e|es|ed|ing)|sends? events?|writes? to (the )?topic)\b/i.test(text ?? "");

export type Org = {
  owner: Map<string, string>;
  queues: Set<string>;
  dependents: Map<string, Set<string>>; // callee -> callers
  producers: Map<string, Set<string>>; // queue -> apps that publish to it
  consumers: Map<string, Set<string>>; // queue -> apps that consume from it
};

export function loadOrg(): Org {
  const org: Org = { owner: new Map(), queues: new Set(), dependents: new Map(), producers: new Map(), consumers: new Map() };
  const apps: any[] = [];
  for (const f of readdirSync(DESCRIBE).sort()) {
    const text = readFileSync(join(DESCRIBE, f), "utf8");
    const doc = f.endsWith(".json") ? JSON.parse(text) : (Bun as any).YAML.parse(text);
    apps.push(...(doc.apps ?? []));
  }
  for (const a of apps) {
    org.owner.set(a.meta.appName, a.meta.owner);
    if (a.meta.kind === "Queue") org.queues.add(a.meta.appName);
  }
  const put = (m: Map<string, Set<string>>, k: string, v: string) => { if (!m.has(k)) m.set(k, new Set()); m.get(k)!.add(v); };
  for (const a of apps) {
    const n = a.meta.appName;
    for (const c of a.collaborators ?? []) {
      if (!c.appName || c.kind === "Person") continue;
      // Upstream: the other app calls this one; Downstream: this one calls the other
      const [caller, callee] = c.direction === "Upstream" ? [c.appName, n] : [n, c.appName];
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

if (import.meta.main) {
  const org = loadOrg();
  for (const q of org.queues) console.log(`${q}: producers [${[...(org.producers.get(q) ?? [])]}] consumers [${[...(org.consumers.get(q) ?? [])]}]`);
  for (const root of [...org.owner.keys()].sort()) {
    const d = blast(org, root, { throughEvents: false }), e = blast(org, root, { throughEvents: true });
    const differs = d.apps.join() !== e.apps.join();
    console.log(`${differs ? "DIFF" : "    "} ${root}: deps ${d.apps.length}/${d.teams.length}, events ${e.apps.length}/${e.teams.length}${differs ? `  +[${e.apps.filter((a) => !d.apps.includes(a))}]` : ""}`);
  }
}
