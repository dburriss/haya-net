import { afterAll, describe, expect, test } from "bun:test";
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import yargs from "yargs";
import { allFlagNames, execute, mapRequest, parseEdges, parsePort, siteCommand, type ExploreRequest } from "./commands.ts";

const repo = resolve(import.meta.dir, "../../..");
const root = mkdtempSync(join(tmpdir(), "haya-explore-test-"));
afterAll(() => rmSync(root, { recursive: true, force: true }));
const ordering = join(repo, "src/Haya.Bun/scripts/fixtures/ordering.json");

const requestOf = (noun: Parameters<typeof mapRequest>[0], verb: string, flags: Record<string, unknown>): ExploreRequest => {
  const r = mapRequest(noun, verb, flags);
  if (!r.ok) throw new Error(r.error);
  return r.value;
};

describe("mapRequest", () => {
  test("ls takes terms, filters (repeated or single), limit and offset", () => {
    const r = requestOf("app", "ls", { terms: ["pay"], system: ["A", "B"], tag: "pci", limit: "5", offset: "2", format: "json", ids: true });
    const verb = r.ask.Verb as any;
    expect(verb.tag).toBe(0);
    const [terms, filters, limit, offset] = verb.fields;
    expect(Array.from(terms)).toEqual(["pay"]);
    expect(Array.from(filters.Systems)).toEqual(["A", "B"]);
    expect(Array.from(filters.Tags)).toEqual(["pci"]);
    expect(limit).toBe(5);
    expect(offset).toBe(2);
    expect(r.ask.Format).toBe("json");
    expect(r.ask.Ids).toBe(true);
  });
  test("ls without limit and offset", () => {
    const verb = requestOf("owner", "ls", {}).ask.Verb as any;
    expect(verb.fields[2]).toBeUndefined();
    expect(verb.fields[3]).toBe(0);
  });
  test("limit and offset must be whole numbers of 0 or more", () => {
    for (const bad of ["x", "-1", "1.5", ""]) {
      const r = mapRequest("app", "ls", { limit: bad });
      expect(r).toEqual({ ok: false, error: `--limit needs a whole number of 0 or more, got '${bad}'` });
    }
    expect(mapRequest("app", "ls", { offset: "-2" })).toEqual({ ok: false, error: "--offset needs a whole number of 0 or more, got '-2'" });
  });
  test("--sort, --asc and --desc go to ls and find; a direction alone or both are usage errors", () => {
    const ls = requestOf("app", "ls", { sort: "density", asc: true }).ask.Verb as any;
    expect(ls.fields[4].tag).toBe(1); // density
    expect(ls.fields[5]).toBe(false);
    const find = requestOf(undefined, "find", { terms: ["a"], sort: "name", desc: true }).ask.Verb as any;
    expect(find.fields[2].tag).toBe(0); // name
    expect(find.fields[3]).toBe(true);
    const none = requestOf("app", "ls", {}).ask.Verb as any;
    expect(none.fields[4]).toBeUndefined();
    expect(none.fields[5]).toBeUndefined();
    expect(mapRequest("app", "ls", { sort: "size", asc: true, desc: true })).toEqual({ ok: false, error: "--asc and --desc cannot be used together." });
    expect(mapRequest("app", "ls", { desc: true })).toEqual({ ok: false, error: "--asc and --desc need --sort." });
    const bad = mapRequest("app", "ls", { sort: "weight" });
    expect(bad.ok).toBe(false);
  });
  test("find has no noun", () => {
    const r = requestOf(undefined, "find", { terms: ["a", "b"] });
    expect(r.ask.Noun).toBeUndefined();
    expect((r.ask.Verb as any).tag).toBe(1);
  });
  test("show, with --full", () => {
    const verb = requestOf("type", "show", { name: "Pay", full: true }).ask.Verb as any;
    expect(verb.tag).toBe(2);
    expect(verb.fields).toEqual(["Pay", true]);
  });
  test("uses and used-by: direction, depth, edges (comma separated or repeated) and --expand", () => {
    const uses = requestOf("app", "uses", { name: "A", depth: "2", edges: ["contains,uses", "inherits"], expand: true }).ask.Verb as any;
    expect(uses.tag).toBe(3);
    expect(uses.fields[0].tag).toBe(0);
    expect(uses.fields[2].Depth).toBe(2);
    expect(Array.from(uses.fields[2].Edges).length).toBe(3);
    expect(uses.fields[2].Expand).toBe(true);
    expect((requestOf("app", "used-by", { name: "A" }).ask.Verb as any).fields[0].tag).toBe(1);
    expect((requestOf("app", "used-by", { name: "A" }).ask.Verb as any).fields[2].Depth).toBe(1);
  });
  test("a depth that is not a number or all says what to use instead", () => {
    const r = mapRequest("app", "uses", { name: "A", depth: "deep" });
    expect(r.ok).toBe(false);
    if (!r.ok) {
      expect(r.error).toContain("Invalid depth 'deep'. Valid: 1, 2, all.");
      expect(r.error).toContain("use impact");
    }
    expect((requestOf("app", "uses", { name: "A", depth: "all" }).ask.Verb as any).fields[2].Depth).toBe(2147483647);
    expect((requestOf("app", "uses", { name: "A", depth: "4" }).ask.Verb as any).fields[2].Depth).toBe(4);
  });
  test("an unknown edge kind lists the kinds", () => {
    expect(parseEdges(["nope"])).toEqual({ ok: false, error: "Unknown edge kind 'nope'. Use: contains, references, inherits, uses, collaborates" });
  });
  test("impact", () => {
    const verb = requestOf("system", "impact", { name: "S", "through-events": true }).ask.Verb as any;
    expect(verb.tag).toBe(4);
    expect(verb.fields).toEqual(["S", true]);
  });
  test("cache directory, inputs and refresh come along", () => {
    const r = requestOf("app", "ls", { cache: "c", input: ["a", "b"], refresh: true });
    expect([r.cacheDir, r.inputs, r.refresh]).toEqual(["c", ["a", "b"], true]);
  });
});

describe("execute", () => {
  const cwd = mkdtempSync(join(root, "cwd-"));
  const run = async (noun: Parameters<typeof mapRequest>[0], verb: string, flags: Record<string, unknown>, redirected = true) => {
    const notes: string[] = [];
    const answer = await execute((l) => notes.push(l), redirected, cwd, requestOf(noun, verb, { cache: join(cwd, "cache"), input: [ordering], ...flags }));
    return { answer, notes };
  };
  test("the first question builds the cache (notes on stderr) and answers", async () => {
    const { answer, notes } = await run("app", "ls", { format: "compact" });
    expect(answer.code).toBe(0);
    expect(answer.out).toMatch(/^haya index · just now · \d+ entities\n/);
    expect(notes[0]).toBe("Building cache for ordering.json ...");
    expect(notes[1]).toMatch(/^Cached \d+ entities in /);
  });
  test("the second reads the cache and prints no note; auto is compact when redirected and text on a terminal", async () => {
    const piped = await run("app", "ls", {});
    expect(piped.notes).toEqual([]);
    expect(piped.answer.out.startsWith("haya index")).toBe(true);
    const tty = await run("app", "ls", {}, false);
    expect(tty.answer.out.startsWith("haya index")).toBe(false);
  });
  test("an unknown name is exit 2 with the message for stderr; with json the resolution is on stdout", async () => {
    const text = (await run("app", "show", { name: "NoSuchApp", format: "text" })).answer;
    expect(text.code).toBe(2);
    expect(text.out).toBe("");
    expect(text.err).toContain("NoSuchApp");
    const json = (await run("app", "show", { name: "NoSuchApp", json: true })).answer;
    expect(json.code).toBe(2);
    expect(JSON.parse(json.out)).toBeTruthy();
  });
  test("find without terms lists what the filters select; with neither it is an error", async () => {
    const listed = (await run(undefined, "find", { terms: [], kind: ["api"], json: true })).answer;
    expect(listed.code).toBe(0);
    const bare = (await run(undefined, "find", { terms: [] })).answer;
    expect(bare.code).toBe(1);
    expect(bare.err).toContain("find needs terms or a filter to list");
    const mixed = (await run(undefined, "find", { terms: [], kind: ["api"], app: ["X"] })).answer;
    expect(mixed.err).toContain("No kind takes all of these filters together: kind, app");
  });
  test("find with no match is still exit 0", async () => {
    expect((await run(undefined, "find", { terms: ["zzzzqqqq"], json: true })).answer.code).toBe(0);
  });
  test("an empty cache says so on stderr", async () => {
    const empty = join(cwd, "empty.json");
    writeFileSync(empty, JSON.stringify({ version: "0.10", apps: [] }));
    const notes: string[] = [];
    const r = await execute((l) => notes.push(l), true, cwd, requestOf("app", "ls", { cache: join(cwd, "empty-cache"), input: [empty] }));
    expect(r.code === 0 || r.code === 1).toBe(true);
    if (r.code === 0) expect(notes.some((n) => n.startsWith("cache has 0 entities"))).toBe(true);
  });
  test("a broken input is exit 1 with an Error: line", async () => {
    const r = await execute(() => {}, true, cwd, requestOf("app", "ls", { cache: join(cwd, "bad-cache"), input: [join(cwd, "missing.json")] }));
    expect(r.code).toBe(1);
    expect(r.err).toStartWith("Error: Input not found");
  });
});

describe("site serve flags", () => {
  const parseServe = (args: string[]) => {
    let seen: { sub: string; argv: Record<string, unknown> } | undefined;
    yargs(["site", "serve", ...args]).command(siteCommand((sub, argv) => { seen = { sub, argv }; })).exitProcess(false).parse();
    return seen!;
  };
  test("all flags parse", () => {
    const { sub, argv } = parseServe(["--port", "9000", "--host", "0.0.0.0", "--cors", "--cache", "d", "--input", "x", "--refresh"]);
    expect(sub).toBe("serve");
    expect(argv["port"]).toBe(9000);
    expect(argv["host"]).toBe("0.0.0.0");
    expect(argv["cors"]).toBe(true);
    expect(argv["cache"]).toBe("d");
    expect(argv["input"]).toBe("x");
    expect(argv["refresh"]).toBe(true);
    expect(parsePort(argv["port"])).toEqual({ ok: true, value: 9000 });
  });
  test("defaults", () => {
    const { argv } = parseServe([]);
    expect(argv["port"]).toBeUndefined();
    expect(argv["host"]).toBeUndefined();
    expect(!argv["cors"]).toBe(true);
    expect(!argv["refresh"]).toBe(true);
    expect(parsePort(argv["port"])).toEqual({ ok: true, value: 8080 });
  });
  test("a port outside 1 to 65535 or not a number is rejected", () => {
    for (const bad of ["0", "70000", "abc", "-1", "1.5"]) {
      const { argv } = parseServe(["--port", bad]);
      expect(parsePort(argv["port"]).ok).toBe(false);
    }
  });
});

// The two stacks must not drift: the flags of the command tree in src/Haya.Cli/Commands.fs and the ones defined here.
describe("flags against Commands.fs", () => {
  // .NET-only: referenced assemblies (include-*), the verbose assembly listing, and the colour switch (yargs has none)
  const dotnetOnly = new Set(["include-references", "include-assembly", "verbose", "no-color"]);
  const longFlags = (source: string, pattern: RegExp) => new Set([...source.matchAll(pattern)].map((m) => m[1]!));
  const commandsFs = readFileSync(join(repo, "src/Haya.Cli/Commands.fs"), "utf8");
  // `Arg.long "name"`, and the filters, which are written `repeatable Ids.FilterSystem "system" ...`
  const fsharp = new Set([...longFlags(commandsFs, /Arg\.long "([a-z0-9-]+)"/g), ...longFlags(commandsFs, /repeatable Ids\.\w+ "([a-z0-9-]+)"/g)]);
  const typescript = new Set([...allFlagNames(() => yargs([])), ...longFlags(readFileSync(join(repo, "src/Haya.Bun/haya.ts"), "utf8"), /\.option\("([a-z0-9-]+)"/g)]);
  const expected = new Set([...fsharp].filter((f) => !dotnetOnly.has(f)));
  const diff = () =>
    [
      ...[...expected].filter((f) => !typescript.has(f)).map((f) => `--${f} is in Commands.fs but not defined for the TypeScript CLI`),
      ...[...typescript].filter((f) => !expected.has(f)).map((f) => `--${f} is defined for the TypeScript CLI but not in Commands.fs`),
    ].join("\n");
  test("every flag of the .NET command tree exists here, and the other way round", () => {
    expect(diff()).toBe("");
  });
  test("the .NET-only exceptions really are in Commands.fs", () => {
    expect([...dotnetOnly].filter((f) => !fsharp.has(f))).toEqual([]);
  });
});
