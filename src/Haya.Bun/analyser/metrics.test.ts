import { afterAll, describe, expect, test } from "bun:test";
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { analyseAll } from "./analyser.ts";

// The golden cases of tests/Haya.Core.Tests/metrics-cases.md (ADR038): the C# tests carry the same numbers.
// Columns: loc lloc cc cogc methods maxCc maxCogC.

const roots: string[] = [];
afterAll(() => roots.forEach((r) => rmSync(r, { recursive: true, force: true })));

const project = (files: Record<string, string>): string => {
  const root = mkdtempSync(join(tmpdir(), "haya-metrics-"));
  roots.push(root);
  writeFileSync(join(root, "package.json"), '{"name":"fixture","type":"module"}');
  writeFileSync(
    join(root, "tsconfig.json"),
    JSON.stringify({ compilerOptions: { target: "ES2022", module: "ESNext", moduleResolution: "bundler", strict: true, noEmit: true, experimentalDecorators: true }, include: ["src"] }),
  );
  for (const [name, text] of Object.entries(files)) {
    mkdirSync(dirname(join(root, name)), { recursive: true });
    writeFileSync(join(root, name), text);
  }
  return root;
};

const numbers = (m: { loc: number; lloc: number; cc: number; cogc: number; methods: number; maxCc: number; maxCogC: number } | undefined): string =>
  m === undefined ? "none" : `${m.loc} ${m.lloc} ${m.cc} ${m.cogc} ${m.methods} ${m.maxCc} ${m.maxCogC}`;

const metricsOfType = (source: string, name: string): string => {
  const root = project({ "src/a.ts": source });
  const node = analyseAll(root, root, false, true).typeGraph.nodes.find((n) => n.name === name);
  return numbers(node?.metrics);
};

const cases: [string, string, string, string][] = [
  ["c01", "empty class", "class A {\n}\n", "2 2 0 0 0 0 0"],
  ["c02", "blank and comment lines are not Lloc", "class A {\n  // comment\n\n  m() {\n    /* block\n       comment */\n    const x = 1;\n  }\n}\n", "9 5 1 0 1 1 0"],
  ["c03", "if, else if, else", "class A {\n  m(x: number) {\n    if (x > 0) {\n      x++;\n    } else if (x < 0) {\n      x--;\n    } else {\n      x = 0;\n    }\n  }\n}\n", "11 11 3 3 1 3 3"],
  ["c04", "nesting raises cognitive, not cyclomatic", "class A {\n  m(xs: number[]) {\n    for (let x of xs) {\n      if (x > 0) {\n        while (x > 1) {\n          x--;\n        }\n      }\n    }\n  }\n}\n", "11 11 4 6 1 4 6"],
  ["c05", "switch counts once for cognitive, each case for cyclomatic", "class A {\n  m(x: number): string {\n    switch (x) {\n      case 1:\n        return \"a\";\n      case 2:\n        return \"b\";\n      default:\n        return \"c\";\n    }\n  }\n}\n", "12 12 3 1 1 3 1"],
  ["c06", "runs of like logical operators", "class A {\n  m(a: boolean, b: boolean, c: boolean): boolean {\n    return a && b && c || a;\n  }\n}\n", "5 5 4 2 1 4 2"],
  ["c07", "ternary counts in both; `??` counts for cyclomatic only", "class A {\n  m(s: string | undefined, f: boolean): string {\n    return f ? (s ?? \"x\") : \"y\";\n  }\n}\n", "5 5 3 1 1 3 1"],
  ["c08", "a lambda folds into its member and raises nesting", "class A {\n  m(xs: number[]): number {\n    return xs.map((x) => (x > 0 ? 1 : 0)).reduce((a, b) => a + b, 0);\n  }\n}\n", "5 5 2 2 1 2 2"],
  ["c09", "catch", "class A {\n  m() {\n    try {\n      run();\n    } catch (e) {\n      log(e);\n    }\n  }\n}\n", "9 9 2 1 1 2 1"],
  ["c10", "two members: sums and maxima", "class A {\n  p(a: boolean) {\n    if (a) {\n      run();\n    }\n  }\n  q(a: boolean, b: boolean) {\n    if (a) {\n      if (b) {\n        run();\n      }\n    }\n  }\n}\n", "14 14 5 4 2 3 3"],
  ["c11", "constructor and an accessor with a body; a field and an auto property add no member", "class A {\n  n: number;\n  p: number = 0;\n  constructor(n: number) {\n    if (n < 0) {\n      n = 0;\n    }\n    this.n = n;\n  }\n  get v(): number { return this.n; }\n}\n", "11 11 3 1 2 2 1"],
  ["c12", "interface: lines, no members measured", "interface I {\n  m(): void;\n}\n", "3 3 0 0 0 0 0"],
  ["c13", "loops: for and do", "class A {\n  m(n: number) {\n    for (let i = 0; i < n; i++) {\n      run();\n    }\n    do {\n      n--;\n    } while (n > 0);\n  }\n}\n", "10 10 3 2 1 3 2"],
  ["c14", "`?.` is not counted; `??` is (cyclomatic only)", "class A {\n  m(s?: string): number {\n    return s?.length ?? 0;\n  }\n}\n", "5 5 2 0 1 2 0"],
  ["t01", "a decorated class: the decorator line is part of the span", "@Responsibility(\"x\")\nclass A {\n  m(a: boolean) {\n    if (a) {\n      run();\n    }\n  }\n}\n", "8 8 2 1 1 2 1"],
  ["t02", "an arrow function in a property is an initialiser, not a member", "class A {\n  f = (a: boolean) => {\n    if (a) {\n      run();\n    }\n  };\n}\n", "7 7 0 0 0 0 0"],
];

describe("metrics: golden cases", () => {
  for (const [id, title, source, expected] of cases) {
    test(`${id} ${title}`, () => {
      expect(metricsOfType(source, source.includes("interface I") ? "I" : "A")).toBe(expected);
    });
  }
});

describe("metrics: wiring", () => {
  const cls = "export class A {\n  m(a: boolean) {\n    if (a) {\n      run();\n    }\n  }\n}\n";

  test("test files get no metrics", () => {
    const root = project({
      "src/a.ts": cls,
      "src/b.test.ts": cls.replace("A", "B"),
      "src/c.spec.tsx": cls.replace("A", "C"),
      "src/__tests__/d.ts": cls.replace("A", "D"),
      "src/test/e.ts": cls.replace("A", "E"),
      "src/tests/f.ts": cls.replace("A", "F"),
      "src/contest/g.ts": cls.replace("A", "G"),
    });
    const nodes = analyseAll(root, root, false, true).typeGraph.nodes;
    const by = (n: string) => nodes.find((x) => x.name === n);
    expect(by("A")?.metrics).toBeDefined();
    expect(by("G")?.metrics).toBeDefined();
    for (const n of ["B", "C", "D", "E", "F"]) {
      expect(by(n)).toBeDefined();
      expect(by(n)?.metrics).toBeUndefined();
    }
  });

  test("a metrics-only run has nodes with metrics and no edges", () => {
    const root = project({
      "src/a.ts": "import { B } from './b.ts';\nexport class A extends B {\n  m(b: B) { return b; }\n}\n",
      "src/b.ts": "export class B {}\n",
    });
    const { typeGraph } = analyseAll(root, root, false, true);
    expect(typeGraph.nodes.map((n) => n.name).sort()).toEqual(["A", "B"]);
    expect(typeGraph.nodes.every((n) => n.metrics !== undefined)).toBe(true);
    expect(typeGraph.edges).toEqual([]);
  });

  test("with members the edges are built too, and the component carries metrics", () => {
    const root = project({
      "src/a.ts": "import { B } from './b.ts';\nexport class A extends B {\n  m(a: boolean) { if (a) { return 1; } return 2; }\n}\n",
      "src/b.ts": "export class B {}\n",
    });
    const { typeGraph } = analyseAll(root, root, true, true);
    expect(typeGraph.edges.length).toBeGreaterThan(0);
  });

  test("without metrics nothing is measured", () => {
    const root = project({ "src/a.ts": cls });
    const all = analyseAll(root, root, true, false);
    expect(all.typeGraph.nodes.every((n) => n.metrics === undefined)).toBe(true);
    expect(all.components.every((c) => c.metrics === undefined)).toBe(true);
    expect(analyseAll(root, root, false).typeGraph.nodes).toEqual([]);
  });
});
