import { afterAll, describe, expect, test } from "bun:test";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, utimesSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import * as Cache from "./cache.ts";
import * as Index from "../fable_output/Haya.Core/Index.ts";
import { ofArray } from "../fable_output/fable_modules/fable-library-ts.5.27.0/List.ts";

const root = mkdtempSync(join(tmpdir(), "haya-cache-test-"));
afterAll(() => rmSync(root, { recursive: true, force: true }));
const scratch = (name: string) => {
  const d = join(root, name);
  mkdirSync(d, { recursive: true });
  return d;
};
const repo = resolve(import.meta.dir, "../../..");
const ordering = join(repo, "src/Haya.Bun/scripts/fixtures/ordering.json");
const billing = join(repo, "src/Haya.Bun/scripts/fixtures/billing.yaml");

describe("chooseInputs", () => {
  const value = (r: Cache.Result<string[]>) => (r.ok ? r.value : r.error);
  test("explicit beats recorded beats configured beats the single tsconfig.json", () => {
    expect(value(Cache.chooseInputs(["a"], ["b"], ["c"], ["d"]))).toEqual(["a"]);
    expect(value(Cache.chooseInputs([], ["b"], ["c"], ["d"]))).toEqual(["b"]);
    expect(value(Cache.chooseInputs([], [], ["c"], ["d"]))).toEqual(["c"]);
    expect(value(Cache.chooseInputs([], [], [], ["d"]))).toEqual(["d"]);
  });
  test("nothing to build from is an error that says what to run", () => {
    expect(value(Cache.chooseInputs([], [], [], []))).toContain("haya cache build");
  });
});

describe("notes", () => {
  test("the empty cache note says how to rebuild", () => {
    expect(Cache.emptyNote("3m ago", 0)).toBe(
      "cache has 0 entities (built 3m ago): no Haya annotations were found in its inputs. After adding annotations, rebuild with: haya cache build",
    );
    expect(Cache.emptyNote("3m ago", 4)).toBeUndefined();
  });
  test("age", () => {
    const now = Date.parse("2026-01-10T12:00:00Z");
    const ago = (ms: number) => Cache.age(new Date(now - ms).toISOString(), now);
    expect(ago(5_000)).toBe("just now");
    expect(ago(3 * 60_000)).toBe("3m ago");
    expect(ago(2 * 3600_000)).toBe("2h ago");
    expect(ago(5 * 86400_000)).toBe("5d ago");
    expect(Cache.age("nonsense")).toBe("unknown age");
  });
  test("a time written by .NET (seven fractional digits) is read", () => {
    expect(Cache.parseTime("2026-01-10T12:00:00.1234567+00:00")).toBe(Date.parse("2026-01-10T12:00:00.123Z"));
  });
  test("stale: names the newest source file newer than the cache, skipping node_modules and dist", () => {
    const dir = scratch("stale");
    mkdirSync(join(dir, "src"), { recursive: true });
    mkdirSync(join(dir, "node_modules/x"), { recursive: true });
    mkdirSync(join(dir, "dist"), { recursive: true });
    writeFileSync(join(dir, "tsconfig.json"), "{}");
    writeFileSync(join(dir, "src/shop.ts"), "");
    writeFileSync(join(dir, "node_modules/x/index.ts"), "");
    writeFileSync(join(dir, "dist/out.ts"), "");
    const old = new Date("2026-01-01T00:00:00Z");
    for (const f of ["tsconfig.json", "src/shop.ts", "node_modules/x/index.ts", "dist/out.ts"]) utimesSync(join(dir, f), old, old);
    const persisted = (createdAt: string) => ({ CreatedAt: createdAt, Inputs: [join(dir, "tsconfig.json")] });
    expect(Cache.staleNote(persisted("2026-02-01T00:00:00.0000000+00:00"))).toBeUndefined();
    // newer files in skipped folders do not count
    const recent = new Date("2026-03-01T00:00:00Z");
    utimesSync(join(dir, "node_modules/x/index.ts"), recent, recent);
    utimesSync(join(dir, "dist/out.ts"), recent, recent);
    expect(Cache.staleNote(persisted("2026-02-01T00:00:00.0000000+00:00"))).toBeUndefined();
    utimesSync(join(dir, "src/shop.ts"), recent, recent);
    expect(Cache.staleNote(persisted("2026-02-01T00:00:00Z"))).toBe("cache is older than src/shop.ts; --refresh to rebuild");
    expect(Cache.staleNote({ CreatedAt: "unreadable", Inputs: [join(dir, "tsconfig.json")] })).toBeUndefined();
    expect(Cache.staleNote({ CreatedAt: "2026-02-01T00:00:00Z", Inputs: [join(dir, "gone.json")] })).toBeUndefined();
  });
  test("stale: a describe file stands for itself", () => {
    const dir = scratch("stale-describe");
    const file = join(dir, "haya.json");
    writeFileSync(file, "{}");
    const recent = new Date("2026-03-01T00:00:00Z");
    utimesSync(file, recent, recent);
    expect(Cache.staleNote({ CreatedAt: "2026-02-01T00:00:00Z", Inputs: [file] })).toBe("cache is older than haya.json; --refresh to rebuild");
    const change = Cache.newestChange({ CreatedAt: "2026-02-01T00:00:00Z", Inputs: [file] });
    expect(change?.shown).toBe("haya.json");
    expect(change?.time).toBe(recent.getTime());
    expect(Cache.newestChange({ CreatedAt: "2026-04-01T00:00:00Z", Inputs: [file] })).toBeUndefined();
  });
});

describe("cache", () => {
  const warn = () => {};
  test("build writes index.json and names.txt, and load reads the same index back", async () => {
    const dir = join(scratch("build"), "cache");
    const built = await Cache.build(dir, repo, [ordering, billing], warn);
    expect(built.ok).toBe(true);
    if (!built.ok) return;
    expect(existsSync(join(dir, "index.json"))).toBe(true);
    const names = readFileSync(join(dir, "names.txt"), "utf8").split("\n").filter((l) => l !== "");
    expect(names.length).toBeGreaterThan(0);
    expect(names.every((l) => l.includes("\t"))).toBe(true);
    const loaded = Cache.load(dir);
    expect(loaded.ok).toBe(true);
    if (!loaded.ok) return;
    expect(Cache.entityCount(loaded.value)).toBe(Cache.entityCount(built.value));
    expect(Array.from(loaded.value.persisted.Inputs)).toEqual([ordering, billing]);
    expect(loaded.value.built).toBe(false);
  });
  test("an index in the .NET writer's shape (seven fractional digits, absolute inputs) loads", async () => {
    const dir = scratch("dotnet-written");
    const built = await Cache.build(join(dir, "first"), repo, [ordering], warn);
    if (!built.ok) throw new Error(built.error);
    const p = built.value.persisted;
    const apps = Index.apps(p);
    if (apps.tag === 1) throw new Error(apps.fields[0]);
    const asDotnet = Index.persist("2026-01-10T12:00:00.1234567+00:00", ofArray(["/some/where/Example.sln"]), "lexical", apps.fields[0], p.TypeGraphs);
    mkdirSync(join(dir, "net"), { recursive: true });
    writeFileSync(join(dir, "net/index.json"), Index.encode(asDotnet));
    const loaded = Cache.load(join(dir, "net"));
    expect(loaded.ok).toBe(true);
    if (loaded.ok) expect(Cache.entityCount(loaded.value)).toBe(Cache.entityCount(built.value));
  });
  test("loadOrBuild builds once, says so, and then reads the cache", async () => {
    const cwd = scratch("lob");
    const dir = join(cwd, "cache");
    const said: string[] = [];
    const first = await Cache.loadOrBuild(dir, false, cwd, [ordering], [], (l) => said.push(l));
    expect(first.ok && first.value.built).toBe(true);
    expect(said[0]).toBe("Building cache for ordering.json ...");
    expect(said[1]).toMatch(/^Cached \d+ entities in [\d.]+ s$/);
    const second = await Cache.loadOrBuild(dir, false, cwd, [], [], (l) => said.push(l));
    expect(second.ok && !second.value.built).toBe(true);
    expect(said.length).toBe(2);
    // a refresh rebuilds from the recorded inputs
    const third = await Cache.loadOrBuild(dir, true, cwd, [], [], (l) => said.push(l));
    expect(third.ok && third.value.built).toBe(true);
    expect(said.length).toBe(4);
  });
  test("loadOrBuild with no cache and no inputs fails", async () => {
    const cwd = scratch("nothing");
    const r = await Cache.loadOrBuild(join(cwd, "cache"), false, cwd, [], [], () => {});
    expect(r.ok).toBe(false);
  });
  test("a missing input is an error", async () => {
    const r = await Cache.build(join(scratch("missing"), "cache"), repo, [join(root, "nope.json")], warn);
    expect(r).toEqual({ ok: false, error: `Input not found: ${join(root, "nope.json")}` });
  });
  test("clear refuses a folder with no index.json and clears a cache", async () => {
    const other = scratch("not-a-cache");
    writeFileSync(join(other, "precious.txt"), "keep");
    const refused = Cache.clear(other);
    expect(refused.tag).toBe("refused");
    expect(existsSync(join(other, "precious.txt"))).toBe(true);
    expect(Cache.clear(join(root, "does-not-exist")).tag).toBe("nothing");
    const dir = join(scratch("clearable"), "cache");
    await Cache.build(dir, repo, [ordering], warn);
    expect(Cache.clear(dir).tag).toBe("cleared");
    expect(existsSync(dir)).toBe(false);
  });
  test("a TypeScript project is analysed into an index with its type graphs", async () => {
    const example = join(repo, "examples/typescript/example");
    const built = await Cache.build(join(scratch("ts"), "cache"), example, [join(example, "tsconfig.json")], warn);
    expect(built.ok).toBe(true);
    if (!built.ok) return;
    const graphs = Array.from(built.value.persisted.TypeGraphs);
    // one graph per app, and the types of the packages that belong to no app (the annotations package) in the shared one (ADR038)
    expect(graphs.filter((g) => !g.Shared).length).toBe(2);
    expect(graphs.filter((g) => g.Shared).length).toBe(1);
    expect(graphs.every((g) => Array.from(g.Nodes).length > 0)).toBe(true);
  });
});
