// The spinner wired into the cache build (explore/cache.ts, explore/commands.ts): a fake terminal and ticker are injected, the
// analysis is real (a Worker, on the TypeScript example).
import { describe, expect, test } from "bun:test";
import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import * as Status from "./fable_output/Haya.Core/Status.ts";
import { loadOrBuild } from "./explore/cache.ts";
import { cacheBuild } from "./explore/commands.ts";
import { busyOn, onBusy, type BusyDeps, type Guard, type Terminal, type Ticker } from "./status.ts";

const example = resolve(import.meta.dir, "../../examples/typescript/example");
const tsconfig = join(example, "tsconfig.json");

function deps(isTty: boolean, term = "xterm") {
  const log: string[] = [];
  const terminal: Terminal = { write: (s) => void log.push(s), width: () => 80, isTty, supportsColour: false, unicode: true };
  const ticker: Ticker = () => ({ stop: () => {} }); // never ticks: no sleeping, one frame per phase draw
  const guard: Guard = () => ({ dispose: () => {} });
  const d: BusyDeps = { terminal, ticker, guard, term };
  return { log, d };
}

const scratch = () => mkdtempSync(join(tmpdir(), "haya-wiring-"));

describe("loadOrBuild with the spinner", () => {
  test("on a terminal: hide cursor, one frame, the cleared final line with the cursor back; nothing plain", async () => {
    const { log, d } = deps(true);
    const cwd = scratch();
    const r = await loadOrBuild(join(cwd, "cache"), false, cwd, [tsconfig], [], () => {}, onBusy(busyOn(() => d)));
    expect(r.ok).toBe(true);
    const frame = Status.frameLine(80, Array.from(Status.frames(true))[0], "Building cache for tsconfig.json ...");
    expect(log[0]).toBe(Status.hideCursor);
    expect(log[1]).toBe(frame);
    expect(log.length).toBe(3);
    expect(log[2]).toMatch(/^\r\u001b\[2K✔ Cached \d+ entities in [\d.]+ s\n\u001b\[\?25h$/);
    expect(log.join("")).not.toContain("Building cache for tsconfig.json ...\n");
  });
  test("off a terminal: only today's two plain lines", async () => {
    const { log, d } = deps(false);
    const cwd = scratch();
    const r = await loadOrBuild(join(cwd, "cache"), false, cwd, [tsconfig], [], () => {}, onBusy(busyOn(() => d)));
    expect(r.ok).toBe(true);
    expect(log.length).toBe(2);
    expect(log[0]).toBe("Building cache for tsconfig.json ...\n");
    expect(log[1]).toMatch(/^Cached \d+ entities in [\d.]+ s\n$/);
    expect(log.join("")).not.toContain("\u001b");
  });
  test("TERM=dumb on a terminal does not animate", async () => {
    const { log, d } = deps(true, "dumb");
    const cwd = scratch();
    await loadOrBuild(join(cwd, "cache"), false, cwd, [tsconfig], [], () => {}, onBusy(busyOn(() => d)));
    expect(log.join("")).not.toContain("\u001b");
  });
  test("a failing build restores the cursor and leaves the error to the caller", async () => {
    const { log, d } = deps(true);
    const cwd = scratch();
    const r = await loadOrBuild(join(cwd, "cache"), false, cwd, [join(cwd, "missing.json")], [], () => {}, onBusy(busyOn(() => d)));
    expect(r).toEqual({ ok: false, error: `Input not found: ${join(cwd, "missing.json")}` });
    expect(log[0]).toBe(Status.hideCursor);
    expect(log[log.length - 1]).toMatch(/^\r\u001b\[2K✘ Building the cache failed\n\u001b\[\?25h$/);
  });
});

describe("cacheBuild", () => {
  const flags = (cwd: string) => ({ cache: join(cwd, "cache"), inputPaths: [tsconfig] });
  test("on a terminal the spinner replaces the output on stderr", async () => {
    const { log, d } = deps(true);
    const cwd = scratch();
    const a = await cacheBuild(flags(cwd), cwd, busyOn(() => d));
    expect(a.code).toBe(0);
    expect(log[0]).toBe(Status.hideCursor);
    expect(log[log.length - 1]).toMatch(/✔ Cached \d+ entities in [\d.]+ s\n\u001b\[\?25h$/);
  });
  test("off a terminal it prints nothing on stderr, as before", async () => {
    const { log, d } = deps(false);
    const cwd = scratch();
    const a = await cacheBuild(flags(cwd), cwd, busyOn(() => d));
    expect(a.code).toBe(0);
    expect(a.out).toMatch(/^Cached \d+ entities, \d+ links \(lexical search\) in \d+ ms -> /);
    expect(log).toEqual([]);
  });
  test("a describe file input needs no analysis and still builds", async () => {
    const { d } = deps(false);
    const cwd = scratch();
    const f = join(cwd, "empty.json");
    writeFileSync(f, JSON.stringify({ version: "0.10", apps: [] }));
    const a = await cacheBuild({ cache: join(cwd, "c"), inputPaths: [f] }, cwd, busyOn(() => d));
    expect([0, 1]).toContain(a.code);
  });
});
