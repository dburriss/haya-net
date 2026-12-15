#!/usr/bin/env bun
// Checks the C# sample data in evals/sample-data against the org-explorer describe files.
//
// Each evals/sample-data/<System>/<App>/<App>.sln is one app: it is described with the Haya tool, the results are merged
// per system and compared with examples/org-explorer/describe/<system lowercase>.(json|yaml).
//
// Compared: the set of apps (by name), the app fields (except tech), responsibilities (as sets) and collaborators
// (as sets, every field). Ignored: tech in app, language, components, members and constructors. Sources are normalised:
// the `evals/sample-data/` prefix is removed, `.ts` is read as `.cs`, a repository URL `https://github.com/x/y` is read as `x/y` and tags are compared as sorted sets.
// With --members, each expected component's dependencies (name, source, via) are also compared, using `describe -d members`.
//
// Usage: bun evals/sample-data/check.ts [--tool <Haya.Tool.dll>] [--no-build] [--members] [--system <Name>]

import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, statSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, relative, resolve } from "node:path";

const sampleDir = import.meta.dir;
const repoRoot = resolve(sampleDir, "..", "..");
const expectedDir = join(repoRoot, "examples", "org-explorer", "describe");
const defaultTool = join(repoRoot, "src", "Haya.Tool", "bin", "Debug", "net10.0", "Haya.Tool.dll");
const SAMPLE_PREFIX = "evals/sample-data/";
const IGNORED_META = new Set(["tech"]);
const CONCURRENCY = 4;

function usage(): never {
  console.log("usage: bun evals/sample-data/check.ts [--tool <Haya.Tool.dll>] [--no-build] [--members] [--system <Name>]");
  process.exit(0);
}

let tool = defaultTool;
let build = true;
let members = false;
let onlySystem: string | undefined;
const argv = Bun.argv.slice(2);
for (let i = 0; i < argv.length; i++) {
  const a = argv[i];
  if (a === "--tool") tool = resolve(argv[++i] ?? usage());
  else if (a === "--no-build") build = false;
  else if (a === "--members") members = true;
  else if (a === "--system") onlySystem = argv[++i] ?? usage();
  else if (a === "--help" || a === "-h") usage();
  else {
    console.error(`unknown argument: ${a}`);
    usage();
  }
}

type App = { system: string; name: string; sln: string };

// ---------------------------------------------------------------------------------------- process helpers

async function run(cmd: string[], cwd: string) {
  const proc = Bun.spawn(cmd, { cwd, stdout: "pipe", stderr: "pipe" });
  const [stdout, stderr, code] = await Promise.all([
    new Response(proc.stdout).text(),
    new Response(proc.stderr).text(),
    proc.exited,
  ]);
  return { code, stdout, stderr };
}

async function mapPool<T, R>(items: T[], n: number, f: (item: T) => Promise<R>): Promise<R[]> {
  const results: R[] = new Array(items.length);
  let next = 0;
  const workers = Array.from({ length: Math.min(n, items.length) }, async () => {
    while (next < items.length) {
      const i = next++;
      results[i] = await f(items[i]);
    }
  });
  await Promise.all(workers);
  return results;
}

// ---------------------------------------------------------------------------------------- discovery

const isDir = (p: string) => existsSync(p) && statSync(p).isDirectory();

function discover(): App[] {
  const apps: App[] = [];
  for (const system of readdirSync(sampleDir).sort()) {
    const sysPath = join(sampleDir, system);
    if (!isDir(sysPath) || system === "Stubs" || system.startsWith(".")) continue;
    for (const name of readdirSync(sysPath).sort()) {
      const appPath = join(sysPath, name);
      const sln = join(appPath, `${name}.sln`);
      if (isDir(appPath) && existsSync(sln)) apps.push({ system, name, sln });
    }
  }
  return apps;
}

function loadExpected(system: string): any[] | undefined {
  for (const ext of ["json", "yaml"]) {
    const file = join(expectedDir, `${system.toLowerCase()}.${ext}`);
    if (!existsSync(file)) continue;
    const text = readFileSync(file, "utf8");
    const doc = ext === "json" ? JSON.parse(text) : Bun.YAML.parse(text);
    return doc.apps ?? [];
  }
  return undefined;
}

// ---------------------------------------------------------------------------------------- describe

type Described = { app: App; apps?: any[]; error?: string };

async function describeApp(app: App, outDir: string, detail?: "members"): Promise<Described> {
  const out = join(outDir, `${app.name}${detail ? "-" + detail : ""}.json`);
  const cmd = [
    "dotnet", tool, "describe", "-f", "json", "-o", out,
    ...(detail ? ["-d", detail] : []),
    relative(repoRoot, app.sln),
  ];
  const { code, stderr } = await run(cmd, repoRoot);
  if (code !== 0) {
    const firstLine = stderr.split("\n").find((l) => l.trim() !== "") ?? `exit ${code}`;
    return { app, error: firstLine.trim() };
  }
  return { app, apps: JSON.parse(readFileSync(out, "utf8")).apps ?? [] };
}

// ---------------------------------------------------------------------------------------- normalising and comparing

const norm = (s: unknown) => String(s ?? "").replace(/^evals\/sample-data\//, "").replace(/\.ts$/, ".cs");

/// The tool writes a repository as a URL (`https://github.com/shop/x`); the code may say `shop/x`. Both are the same repository.
/// The tool lowercases and sorts tags; compare them as sets.
const tagSet = (v: unknown) => (Array.isArray(v) ? v : String(v).split(",")).map((t) => String(t).trim().toLowerCase()).sort().join(",");
const repo = (s: unknown) => String(s ?? "").replace(/^https:\/\/github\.com\//, "");

/// A stable key for an object: sorted fields, empty values dropped (so a missing field and "" are the same), sources
/// normalised.
function keyOf(o: Record<string, unknown>): string {
  const out: Record<string, string> = {};
  for (const k of Object.keys(o).sort()) {
    const v = o[k];
    if (v === undefined || v === null || v === "") continue;
    out[k] = k === "componentSource" || k === "source" ? norm(v) : k === "repository" ? repo(v) : k === "tags" ? tagSet(v) : String(v);
  }
  return JSON.stringify(out);
}

function compareSets(label: string, expected: string[], actual: string[], diffs: string[]) {
  const e = new Set(expected);
  const a = new Set(actual);
  for (const k of e) if (!a.has(k)) diffs.push(`${label} missing: ${k}`);
  for (const k of a) if (!e.has(k)) diffs.push(`${label} not expected: ${k}`);
}

function compareApps(expectedApps: any[], actualApps: any[]): string[] {
  const diffs: string[] = [];
  const exp = new Map<string, any>(expectedApps.map((a) => [a.app?.name ?? "", a]));
  const act = new Map<string, any>(actualApps.map((a) => [a.app?.name ?? "", a]));

  for (const name of exp.keys()) if (!act.has(name)) diffs.push(`app missing: ${name}`);
  for (const name of act.keys()) if (!exp.has(name)) diffs.push(`app not expected: ${name}`);

  for (const [name, e] of exp) {
    const a = act.get(name);
    if (!a) continue;
    const prefix = `${name}:`;

    const metaKeys = new Set([...Object.keys(e.app ?? {}), ...Object.keys(a.app ?? {})]);
    for (const f of [...metaKeys].sort()) {
      if (IGNORED_META.has(f)) continue;
      const same = f === "repository" ? repo : f === "tags" ? tagSet : String;
      const ev = same(e.app?.[f] ?? "");
      const av = same(a.app?.[f] ?? "");
      if (ev !== av) diffs.push(`${prefix} app.${f}: expected "${ev}", got "${av}"`);
    }

    compareSets(
      `${prefix} responsibility`,
      (e.responsibilities ?? []).map(keyOf),
      (a.responsibilities ?? []).map(keyOf),
      diffs,
    );
    compareSets(
      `${prefix} collaborator`,
      (e.collaborators ?? []).map(keyOf),
      (a.collaborators ?? []).map(keyOf),
      diffs,
    );
  }
  return diffs;
}

function compareMembers(expectedApps: any[], actualApps: any[]): string[] {
  const diffs: string[] = [];
  const act = new Map<string, any>(actualApps.map((a) => [a.app?.name ?? "", a]));
  for (const e of expectedApps) {
    const appName = e.app?.name ?? "";
    const a = act.get(appName);
    if (!a) continue;
    const actComps = new Map<string, any>((a.components ?? []).map((c: any) => [c.name, c]));
    for (const ec of e.components ?? []) {
      const prefix = `${appName}.${ec.name}`;
      const ac = actComps.get(ec.name);
      if (!ac) {
        diffs.push(`${prefix}: component missing`);
        continue;
      }
      const depKey = (d: any) => `${d.name}|${norm(d.source)}|${(d.via ?? []).join(">")}`;
      compareSets(
        `${prefix} dependency`,
        (ec.dependencies ?? []).map(depKey),
        (ac.dependencies ?? []).map(depKey),
        diffs,
      );
    }
  }
  return diffs;
}

// ---------------------------------------------------------------------------------------- main

if (build) {
  console.log("building src/Haya.Tool ...");
  const { code, stdout, stderr } = await run(["dotnet", "build", "src/Haya.Tool"], repoRoot);
  if (code !== 0) {
    console.error(stdout.split("\n").slice(-25).join("\n"));
    console.error(stderr.split("\n").slice(-10).join("\n"));
    console.error("build failed");
    process.exit(2);
  }
}

if (!existsSync(tool)) {
  console.error(`tool not found: ${tool} (build it, or pass --tool)`);
  process.exit(2);
}

const outDir = mkdtempSync(join(tmpdir(), "haya-sample-check-"));
mkdirSync(join(outDir, "members"), { recursive: true });

const allApps = discover().filter((a) => !onlySystem || a.system.toLowerCase() === onlySystem.toLowerCase());
const sampleSystems = readdirSync(sampleDir).filter((s) => isDir(join(sampleDir, s)) && s !== "Stubs" && !s.startsWith("."));
const expectedSystems = readdirSync(expectedDir).map((f) => f.replace(/\.(json|yaml)$/, ""));
// every system in the sample data or in the org-explorer describe files, by name (case-insensitive)
const systems = [...new Set([...sampleSystems, ...expectedSystems].map((s) => s.toLowerCase()))]
  .filter((s) => !onlySystem || s === onlySystem.toLowerCase())
  .sort();

console.log(`describing ${allApps.length} apps in ${systems.length} systems ...`);
const described = await mapPool(allApps, CONCURRENCY, (app) => describeApp(app, outDir));
const describedMembers = members
  ? await mapPool(allApps, CONCURRENCY, (app) => describeApp(app, join(outDir, "members"), "members"))
  : [];

let failures = 0;
for (const system of systems) {
  const diffs: string[] = [];
  const expected = loadExpected(system);
  const sysName = sampleSystems.find((s) => s.toLowerCase() === system) ?? system;
  if (!expected) diffs.push(`no expected describe file in examples/org-explorer/describe for ${sysName}`);
  if (!sampleSystems.some((s) => s.toLowerCase() === system)) diffs.push(`no sample data folder for ${sysName}`);

  const actualApps: any[] = [];
  const memberApps: any[] = [];
  for (const d of described.filter((x) => x.app.system.toLowerCase() === system)) {
    if (d.error) diffs.push(`describe failed for ${d.app.name}: ${d.error}`);
    else actualApps.push(...(d.apps ?? []));
  }
  if (members) {
    for (const d of describedMembers.filter((x) => x.app.system.toLowerCase() === system)) {
      if (!d.error) memberApps.push(...(d.apps ?? []));
    }
  }

  if (expected) {
    diffs.push(...compareApps(expected, actualApps));
    if (members) diffs.push(...compareMembers(expected, memberApps));
  }

  const status = diffs.length === 0 ? "PASS" : "FAIL";
  if (diffs.length) failures++;
  console.log(`${status}  ${sysName}  (${actualApps.length} of ${expected?.length ?? "?"} apps)`);
  for (const line of diffs) console.log(`      ${line}`);
}

console.log("");
console.log(failures === 0 ? "all systems pass" : `${failures} system(s) failing`);
if (failures > 0) console.log(`describe outputs: ${outDir}`);
process.exit(failures === 0 ? 0 : 1);
