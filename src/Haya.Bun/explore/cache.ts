// The cache the explore commands read: the TypeScript counterpart of `Haya.Tool`'s IndexStore.fs. It writes the same files
// (`index.json` through `Index.encode`, `names.txt` through `Query.namesText`), so a cache built by either tool loads in the other.
// The Ferret search docs of the .NET tool are not written (Ferret is .NET only): this CLI ranks by `Query`'s own score, and the
// .NET tool does the same for a cache that has no `docs.json`.
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from "node:fs";
import { basename, dirname, extname, join, relative, resolve } from "node:path";
import { AnalysisError } from "../analyser/analyser.ts";
import { analyseAllAsync } from "../analyser/analyseAsync.ts";
import * as Status from "../fable_output/Haya.Core/Status.ts";
import { saying, track, type Start } from "../status.ts";
import { toFableApps } from "../analyser/bridge.ts";
import { Detail, RepositorySettingsModule_none, type RepositorySettings } from "../fable_output/Haya.Core/Types.ts";
import type { App } from "../fable_output/Haya.Core/Model.ts";
import * as Graph from "../fable_output/Haya.Core/Graph.ts";
import * as Index from "../fable_output/Haya.Core/Index.ts";
import * as Query from "../fable_output/Haya.Core/Query.ts";
import { apps as decodeApps, isDescribeFile } from "../fable_output/Haya.Core/Decode.ts";
import { apps as mergeApps } from "../fable_output/Haya.Core/Merge.ts";
import { IO_readAllText } from "../fable_output/Haya.Core/IO.ts";
import { ofArray } from "../fable_output/fable_modules/fable-library-ts.5.27.0/List.ts";

export const defaultDir = ".haya/cache";

/** A loaded index: the model, the raw persisted document and where it lives. */
export interface Store {
  dir: string;
  persisted: Index.Persisted;
  index: Index.Index;
  /** True when this run built it (so there is no point in saying it is stale). */
  built: boolean;
}

export type Result<T> = { ok: true; value: T } | { ok: false; error: string };
const ok = <T>(value: T): Result<T> => ({ ok: true, value });
const fail = <T = never>(error: string): Result<T> => ({ ok: false, error });

export const indexFile = (dir: string) => join(dir, "index.json");
/** The names shell completion offers, one `<noun><TAB><name>` per line, beside `index.json`. */
export const namesFile = (dir: string) => join(dir, "names.txt");

const length = (xs: Iterable<unknown>): number => Array.from(xs).length;
export const entityCount = (store: { index: Index.Index }): number => length(store.index.Entities);

const indexOf = (apps: App[], typeGraphs: Index.TypeGraph[]): Index.Index =>
  Index.ofGraph(Graph.ofApps(Detail.Members, ofArray(apps)), ofArray(typeGraphs));

const writeNames = (dir: string, index: Index.Index) => writeFileSync(namesFile(dir), Query.namesText(Query.names(index)) + "\n");

// ------------------------------------------------------------------------------------------ analysing

/** What the inputs hold: the merged apps, and the type graph of each analysed input shared out by app. */
export interface Loaded {
  apps: App[];
  typeGraphs: Index.TypeGraph[];
}

/** Loads every input (a describe file, or an analysed tsconfig.json or directory, with members and the type graph) and merges them. */
export const loadApps = async (paths: string[], cwd: string, warn: (line: string) => void, phase: (label: string) => void = () => {}, repository: RepositorySettings = RepositorySettingsModule_none): Promise<Result<Loaded>> => {
  const apps: App[] = [];
  const typeGraphs: Index.TypeGraph[] = [];
  try {
    for (const path of paths) {
      if (!existsSync(path)) return fail(`Input not found: ${path}`);
      if (isDescribeFile(path)) {
        const decoded = decodeApps(path, IO_readAllText(path));
        if (decoded.tag === 1) return fail(decoded.fields[0]);
        apps.push(...decoded.fields[0]);
      } else {
        const loaded = toFableApps(await analyseAllAsync(path, cwd, true, phase, true), repository);
        for (const d of loaded.diagnostics.filter((d) => !d.isError)) warn(`Warning: ${d.message}`);
        const errors = loaded.diagnostics.filter((d) => d.isError);
        if (errors.length > 0) return fail(errors.map((d) => d.message).join("\n"));
        apps.push(...loaded.apps);
        typeGraphs.push(...loaded.typeGraphs);
      }
    }
  } catch (e) {
    return fail(e instanceof AnalysisError ? e.message : e instanceof Error ? e.message : String(e));
  }
  const [merged, warnings] = mergeApps(ofArray(apps));
  for (const w of warnings) warn(`Warning: ${w}`);
  return ok({ apps: Array.from(merged), typeGraphs });
};

/**
 * Analyses `paths` (members and type graph, each in a Worker) and writes the index and the names file. Only the lexical search
 * exists here. `warn` gets the analysis warnings, `phase` the label of each analysis phase.
 */
export const build = async (
  dir: string,
  cwd: string,
  paths: string[],
  warn: (line: string) => void,
  search = "lexical",
  phase: (label: string) => void = () => {},
  repository: RepositorySettings = RepositorySettingsModule_none,
): Promise<Result<Store>> => {
  const loaded = await loadApps(paths, cwd, warn, phase, repository);
  if (!loaded.ok) return loaded;
  const { apps, typeGraphs } = loaded.value;
  const inputs = paths.map((p) => resolve(cwd, p));
  const persisted = Index.persist(new Date().toISOString(), ofArray(inputs), search, ofArray(apps), ofArray(typeGraphs));
  const index = indexOf(apps, typeGraphs);
  mkdirSync(dir, { recursive: true });
  writeFileSync(indexFile(dir), Index.encode(persisted));
  writeNames(dir, index);
  return ok({ dir, persisted, index, built: true });
};

// ------------------------------------------------------------------------------------------ loading and clearing

export type ClearResult = { tag: "cleared" } | { tag: "nothing" } | { tag: "refused"; reason: string };

/** Deletes the cache directory. Refuses unless it holds an `index.json`, so a wrong `--cache` never wipes another folder. */
export const clear = (dir: string): ClearResult => {
  if (!existsSync(dir)) return { tag: "nothing" };
  if (!existsSync(indexFile(dir))) {
    return { tag: "refused", reason: `Refusing to clear ${dir}: it has no index.json, so it does not look like a haya cache. Nothing was deleted.` };
  }
  try {
    rmSync(dir, { recursive: true, force: true });
    return { tag: "cleared" };
  } catch (e) {
    return { tag: "refused", reason: `Could not clear ${dir}: ${e instanceof Error ? e.message : String(e)}` };
  }
};

const readPersisted = (dir: string): Result<Index.Persisted> => {
  let text: string;
  try {
    text = readFileSync(indexFile(dir), "utf8");
  } catch (e) {
    return fail(`Cannot read ${indexFile(dir)}: ${e instanceof Error ? e.message : String(e)}. Rebuild with: haya cache build <inputs...>`);
  }
  const decoded = Index.decode(text);
  return decoded.tag === 0 ? ok(decoded.fields[0]) : fail(`Cannot read ${indexFile(dir)}: ${decoded.fields[0]}. Rebuild with: haya cache build <inputs...>`);
};

export const load = (dir: string): Result<Store> => {
  const persisted = readPersisted(dir);
  if (!persisted.ok) return persisted;
  const p = persisted.value;
  const apps = Index.apps(p);
  if (apps.tag === 1) return fail(apps.fields[0]);
  return ok({ dir, persisted: p, index: indexOf(Array.from(apps.fields[0]), Array.from(p.TypeGraphs)), built: false });
};

/**
 * The inputs a build uses: `--input` paths, else (on a refresh) the ones the index records, else `cache.inputs` from config,
 * else the single tsconfig.json in the current directory (`projects`, as the files found there).
 */
export const chooseInputs = (explicit: string[], recorded: string[], configured: string[], projects: string[]): Result<string[]> => {
  const first = [explicit, recorded, configured].find((xs) => xs.length > 0);
  if (first) return ok(first);
  if (projects.length === 1) return ok(projects);
  return fail("No cache and nothing to build one from. Run: haya cache build <tsconfig.json or describe files...>");
};

/** Writes `names.txt` for an index built before it existed, or before it had a noun on each line (quietly: completion is a convenience). */
const ensureNames = (store: Store) => {
  try {
    const file = namesFile(store.dir);
    const first = existsSync(file) ? readFileSync(file, "utf8").split(/\r?\n/).find((l) => l.trim() !== "") : undefined;
    const current = existsSync(file) && (first === undefined || first.includes("\t"));
    if (!current) writeNames(store.dir, store.index);
  } catch {
    /* completion is a convenience */
  }
};

/**
 * Uses the index when there is one (and no refresh was asked for); otherwise builds it from `--input` paths, the inputs
 * recorded in an earlier index (a refresh), `cache.inputs` from config, or the single tsconfig.json in the current directory.
 * `say` receives the progress lines (the caller sends them to stderr); `start` replaces it with a sink (the spinner on a terminal).
 */
export const loadOrBuild = async (
  dir: string,
  refresh: boolean,
  cwd: string,
  inputs: string[],
  configured: string[],
  say: (line: string) => void,
  start: Start = saying(say),
  repository: RepositorySettings = RepositorySettingsModule_none,
): Promise<Result<Store>> => {
  const exists = existsSync(indexFile(dir));
  if (exists && !refresh) {
    const loaded = load(dir);
    if (loaded.ok) ensureNames(loaded.value);
    return loaded;
  }
  const recordedIndex = exists ? readPersisted(dir) : undefined;
  const recorded = recordedIndex?.ok ? Array.from(recordedIndex.value.Inputs) : [];
  const tsconfig = join(cwd, "tsconfig.json");
  const chosen = chooseInputs(inputs, recorded, configured, existsSync(tsconfig) ? [tsconfig] : []);
  if (!chosen.ok) return chosen;
  const paths = chosen.value;
  const sink = start(paths.map((p) => basename(p)));
  const started = performance.now();
  // a describe file or a cache written by .NET may record a search mode this CLI cannot build: it is lexical here
  const built = await track(
    sink,
    (store: Store): [string, string | undefined] => {
      const line = Status.cachedLine(entityCount(store), Status.seconds(performance.now() - started));
      return [line, line];
    },
    "Building the cache failed",
    () => build(dir, cwd, paths, sink.warn, "lexical", sink.phase, repository),
  );
  return built;
};

// ------------------------------------------------------------------------------------------ notes

/** What a project file stands for: a tsconfig.json or a directory stands for the sources under it, a describe file for itself. */
const tsExtensions = new Set([".ts", ".tsx", ".mts", ".cts"]);
const tsNames = new Set(["package.json", "tsconfig.json"]);
const tsSkipped = new Set(["node_modules", "dist", ".git", ".haya", "bin", "obj"]);
// a cache built by the .NET tool records solutions and projects: the same files it watches
const netExtensions = new Set([".cs", ".csproj", ".fs", ".fsproj", ".sln", ".slnx", ".props", ".ts", ".tsx", ".mts", ".cts"]);
const netSkipped = new Set(["bin", "obj", "node_modules", ".git", ".haya"]);
const netProjects = new Set([".sln", ".slnx", ".csproj", ".fsproj"]);

const walk = (root: string, wanted: (file: string) => boolean, skipped: Set<string>): [string, string][] => {
  const found: [string, string][] = [];
  const pending = [root];
  while (pending.length > 0) {
    const dir = pending.pop()!;
    let entries;
    try {
      entries = readdirSync(dir, { withFileTypes: true });
    } catch {
      continue;
    }
    for (const e of entries) {
      const full = join(dir, e.name);
      if (e.isDirectory()) {
        if (!skipped.has(e.name)) pending.push(full);
      } else if (wanted(e.name)) found.push([full, relative(root, full).split("\\").join("/")]);
    }
  }
  return found;
};

/** The (path, shown) pairs of the files whose change makes a cache stale: the counterpart of `IndexStore.sourceFilesOf`. */
export const sourceFilesOf = (input: string): [string, string][] => {
  if (!existsSync(input)) return [];
  const isDir = statSync(input).isDirectory();
  const ext = extname(input).toLowerCase();
  if (netProjects.has(ext)) return walk(dirname(input), (f) => netExtensions.has(extname(f).toLowerCase()), netSkipped);
  if (isDir) return walk(input, (f) => tsExtensions.has(extname(f).toLowerCase()) || tsNames.has(f), tsSkipped);
  if (basename(input).toLowerCase() === "tsconfig.json" || (ext === ".json" && basename(input).startsWith("tsconfig"))) {
    return walk(dirname(input), (f) => tsExtensions.has(extname(f).toLowerCase()) || tsNames.has(f), tsSkipped);
  }
  return [[input, basename(input)]];
};

/** A date from the persisted `createdAt`; .NET writes seven fractional digits, which not every JS engine reads. */
export const parseTime = (text: string): number | undefined => {
  const t = Date.parse(text.replace(/(\.\d{3})\d+/, "$1"));
  return Number.isNaN(t) ? undefined : t;
};

/**
 * The newest source file of the index's inputs (path as shown, and its mtime in ms) when it is newer than the index itself.
 * None when the index is current, or an input is gone or has no usable time. The counterpart of `IndexStore.newestChange`.
 */
export const newestChange = (persisted: { CreatedAt: string; Inputs: Iterable<string> }): { shown: string; time: number } | undefined => {
  const built = parseTime(persisted.CreatedAt);
  if (built === undefined) return undefined;
  const files = Array.from(persisted.Inputs).flatMap(sourceFilesOf).map(([path, shown]) => ({ shown, time: statSync(path).mtimeMs }));
  files.sort((a, b) => b.time - a.time);
  const newest = files[0];
  return newest && newest.time > built ? newest : undefined;
};

/** The newest source file when it is newer than the index: `cache is older than src/shop.ts; --refresh to rebuild`. */
export const staleNote = (persisted: { CreatedAt: string; Inputs: Iterable<string> }): string | undefined => {
  const newest = newestChange(persisted);
  return newest ? `cache is older than ${newest.shown}; --refresh to rebuild` : undefined;
};

/** A cache with no entities answers every query with nothing, which looks like an answer: say what it means. */
export const emptyNote = (age: string, entities: number): string | undefined =>
  entities === 0
    ? `cache has 0 entities (built ${age}): no Haya annotations were found in its inputs. After adding annotations, rebuild with: haya cache build`
    : undefined;

/** `3m ago`, `2h ago`, `5d ago`. */
export const age = (createdAt: string, now = Date.now()): string => {
  const t = parseTime(createdAt);
  if (t === undefined) return "unknown age";
  const seconds = (now - t) / 1000;
  if (seconds < 60) return "just now";
  if (seconds / 60 < 60) return `${Math.trunc(seconds / 60)}m ago`;
  if (seconds / 3600 < 48) return `${Math.trunc(seconds / 3600)}h ago`;
  return `${Math.trunc(seconds / 86400)}d ago`;
};
