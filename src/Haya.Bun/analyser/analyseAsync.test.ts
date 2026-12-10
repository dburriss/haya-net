import { describe, expect, test } from "bun:test";
import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { analyseAll, AnalysisError } from "./analyser.ts";
import { analyseAllAsync } from "./analyseAsync.ts";

const example = resolve(import.meta.dir, "../../../examples/typescript/example");
const tsconfig = join(example, "tsconfig.json");

describe("analyseAllAsync (a real Worker)", () => {
  test("gives the same Analysis as the synchronous analyser, and reports the phase", async () => {
    const phases: string[] = [];
    const async_ = await analyseAllAsync(tsconfig, example, true, (p) => phases.push(p));
    expect(async_).toEqual(analyseAll(tsconfig, example, true));
    expect(phases).toEqual(["Analysing tsconfig.json"]);
  });
  test("withMembers is passed through", async () => {
    const without = await analyseAllAsync(tsconfig, example, false);
    expect(without).toEqual(analyseAll(tsconfig, example, false));
  });
  test("an unknown input rejects with the same AnalysisError (problems intact)", async () => {
    const missing = join(tmpdir(), "haya-no-such-dir", "tsconfig.json");
    let sync: AnalysisError | undefined;
    try {
      analyseAll(missing, example, true);
    } catch (e) {
      sync = e as AnalysisError;
    }
    expect(sync).toBeInstanceOf(AnalysisError);
    const err = await analyseAllAsync(missing, example, true).catch((e) => e);
    expect(err).toBeInstanceOf(AnalysisError);
    expect(err.problems).toEqual(sync!.problems);
    expect(err.message).toBe(sync!.message);
  });
  test("problems with a file and line survive the trip", async () => {
    const dir = mkdtempSync(join(tmpdir(), "haya-async-"));
    writeFileSync(join(dir, "tsconfig.json"), "{ not json");
    let sync: AnalysisError | undefined;
    try {
      analyseAll(join(dir, "tsconfig.json"), dir, true);
    } catch (e) {
      sync = e as AnalysisError;
    }
    const err = await analyseAllAsync(join(dir, "tsconfig.json"), dir, true).catch((e) => e);
    if (sync) {
      expect(err).toBeInstanceOf(AnalysisError);
      expect(err.problems).toEqual(sync.problems);
    } else {
      expect(err).toBeInstanceOf(Error);
    }
  });
});
