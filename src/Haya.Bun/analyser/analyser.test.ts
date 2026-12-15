import { afterAll, describe, expect, test } from "bun:test";
import { mkdirSync, mkdtempSync, rmSync, symlinkSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join, resolve } from "node:path";
import { AnalysisError, analyse, analyseAll, analyseWithMembers, type CollaboratorInfo, type DescriptorInfo } from "./analyser.ts";
import { toFableApp, toFableApps } from "./bridge.ts";
import { RepositorySettings } from "../fable_output/Haya.Core/Types.ts";
import { value as unwrapOption } from "../fable_output/fable_modules/fable-library-ts.5.27.0/Option.ts";
import { empty as emptyList } from "../fable_output/fable_modules/fable-library-ts.5.27.0/List.ts";

const annotations = resolve(import.meta.dir, "../../Haya.TypeScript");
const roots: string[] = [];

/** Create a throwaway project with `@haya/annotations` installed and the given source files. */
const project = (files: Record<string, string>): string => {
  const root = mkdtempSync(join(tmpdir(), "haya-analyser-"));
  roots.push(root);
  mkdirSync(join(root, "node_modules/@haya"), { recursive: true });
  symlinkSync(annotations, join(root, "node_modules/@haya/annotations"));
  writeFileSync(join(root, "package.json"), '{"name":"fixture","type":"module"}');
  writeFileSync(
    join(root, "tsconfig.json"),
    JSON.stringify({ compilerOptions: { target: "ES2022", module: "ESNext", moduleResolution: "bundler", strict: true, noEmit: true }, include: ["src"] }),
  );
  for (const [name, text] of Object.entries(files)) {
    mkdirSync(dirname(join(root, name)), { recursive: true });
    writeFileSync(join(root, name), text);
  }
  return root;
};

afterAll(() => roots.forEach((r) => rmSync(r, { recursive: true, force: true })));

const imports = `import { AppKind, Collaborator, Direction, Important, app, Relationship, Responsibility } from "@haya/annotations";\n`;
const definers = `import { AppKind, Direction, Relationship, defineCollaborator, defineApp, defineResponsibility, defineImportant, app } from "@haya/annotations";\n`;
const problemsOf = (root: string): string[] => {
  try {
    analyse(root, root);
  } catch (e) {
    if (e instanceof AnalysisError) return e.problems.map((p) => `${p.file}:${p.line}:${p.column} ${p.message}`);
    throw e;
  }
  throw new Error("expected an AnalysisError");
};

describe("analyse", () => {
  test("reads responsibilities, collaborators and app with defaults", () => {
    const root = project({
      "src/a.ts":
        imports +
        `app({ name: "App", system: "Sys" });
@Responsibility({ description: "Does things" })
@Collaborator({ name: "Other", direction: Direction.Upstream, relationship: Relationship.External, technology: "Go", description: \`tpl\` })
export class Thing {}
@Collaborator({ name: "Plain" })
export class Plain {}
@Collaborator({ name: "Customer", direction: Direction.Upstream, relationship: Relationship.External, kind: AppKind.Person })
export class Shopper {}`,
    });
    const ds = analyse(root, root);
    expect(ds.map((d) => d.kind)).toEqual(["responsibility", "collaborator", "collaborator", "collaborator", "app"]);
    expect(ds[0]).toEqual({ kind: "responsibility", description: "Does things", componentName: "Thing", componentSource: "src/a.ts", tags: [], app: "", project: "." });
    const other = ds[1] as CollaboratorInfo;
    expect(other).toMatchObject({ name: "Other", direction: "Upstream", relationship: "External", tech: "Go", description: "tpl", protocol: "", owner: "" });
    // unset properties default like Haya.Roslyn: "", Downstream, Internal
    expect(ds[2]).toMatchObject({ name: "Plain", direction: "Downstream", relationship: "Internal", tech: "", protocol: "", appKind: "Unspecified" });
    // a person: what the collaborator is, separate from where it sits (relationship)
    expect(ds[3]).toMatchObject({ name: "Customer", direction: "Upstream", relationship: "External", appKind: "Person" });
    expect(ds[4]).toEqual({ kind: "app", name: "App", description: "", system: "Sys", repository: "", owner: "", tech: "", appKind: "Unspecified", lifecycle: "", tier: "", tags: [], project: "." });
  });

  test("reads @User: upstream, a person unless told otherwise, named by the first argument", () => {
    const root = project({
      "src/a.ts":
        `import { App, AppKind, Collaborator, Relationship, User } from "@haya/annotations";
@App({ name: "Web", system: "Shop" })
@User("Customer", { relationship: Relationship.External, description: "Pays", dataDescription: "Uses the web" })
export class WebApp {}
@User("Shopper App", { kind: AppKind.MobileApp, dataDescription: "Checks out" })
@User("Support Agent", { kind: AppKind.Agent, protocol: "MCP" })
@Collaborator({ name: "Db", system: "Shop" })
export class Screen {}
@User("Visitor")
export class Landing {}`,
    });
    const cs = analyse(root, root).filter((d): d is CollaboratorInfo => d.kind === "collaborator");
    const get = (name: string) => cs.find((c) => c.name === name)!;
    expect(get("Customer")).toMatchObject({ user: true, direction: "Upstream", appKind: "Person", relationship: "External", description: "Pays", dataDescription: "Uses the web", system: "" });
    expect(get("Shopper App")).toMatchObject({ user: true, appKind: "MobileApp", dataDescription: "Checks out", relationship: "Internal" });
    expect(get("Support Agent")).toMatchObject({ user: true, appKind: "Agent", protocol: "MCP" });
    expect(get("Visitor")).toMatchObject({ user: true, appKind: "Person", description: "", componentName: "Landing" });
    expect(get("Db")).toMatchObject({ user: false, direction: "Downstream", appKind: "Unspecified" });
    // on the class that carries @App it attaches to the app as a whole: no class; on another class, that class
    expect(get("Customer")).toMatchObject({ componentName: "", componentSource: "" });
    expect(get("Shopper App")).toMatchObject({ componentName: "Screen", componentSource: "src/a.ts" });
  });

  test("a @User cannot name a system or a direction, and needs a static name", () => {
    const withSystem = project({ "src/a.ts": `import { User } from "@haya/annotations";\n@User("X", { system: "S" })\nexport class A {}` });
    expect(problemsOf(withSystem)[0]).toMatch(/Unknown option 'system' for @User/);
    const withDirection = project({ "src/a.ts": `import { Direction, User } from "@haya/annotations";\n@User("X", { direction: Direction.Downstream } as any)\nexport class A {}` });
    expect(problemsOf(withDirection).some((p) => /Unknown option 'direction' for @User|options must be an object literal/.test(p))).toBe(true);
    const computed = project({ "src/a.ts": `import { User } from "@haya/annotations";\nconst n = "X";\n@User(n)\nexport class A {}` });
    expect(problemsOf(computed)[0]).toMatch(/needs the name of the user as a string literal/);
  });

  test("defineUser makes a custom user with defaults, the name given by the defaults or at the usage site", () => {
    const root = project({
      "src/a.ts":
        `import { AppKind, Relationship, User, defineUser } from "@haya/annotations";
export const SupportAgent = defineUser({ name: "Support Agent", kind: AppKind.Agent, relationship: Relationship.Internal, protocol: "MCP" });
export const AnyAgent = defineUser({ kind: AppKind.Agent });
@SupportAgent({ dataDescription: "refunds" })
export class Console {}
@AnyAgent("Triage Agent", { dataDescription: "labels" })
export class Triage {}`,
    });
    const cs = analyse(root, root).filter((d): d is CollaboratorInfo => d.kind === "collaborator");
    expect(cs[0]).toMatchObject({ name: "Support Agent", user: true, appKind: "Agent", protocol: "MCP", dataDescription: "refunds", componentName: "Console" });
    expect(cs[1]).toMatchObject({ name: "Triage Agent", user: true, appKind: "Agent", dataDescription: "labels", componentName: "Triage" });
  });

  test("the deprecated meta() is read like app(), with appName for name", () => {
    const old = project({ "src/a.ts": `import { meta } from "@haya/annotations";\nmeta({ appName: "Shop", system: "Sys", technology: "Bun", tier: "1" });` });
    const current = project({ "src/a.ts": imports + `app({ name: "Shop", system: "Sys", technology: "Bun", tier: "1" });` });
    expect(analyse(old, old)).toEqual(analyse(current, current));
    expect(analyse(old, old)[0]).toMatchObject({ kind: "app", name: "Shop", system: "Sys", tech: "Bun", tier: "1" });
    // defineMeta is the deprecated defineApp
    const custom = project({
      "src/a.ts": `import { defineMeta } from "@haya/annotations";\nexport const acme = defineMeta({ owner: "Acme Team" });\nacme({ appName: "Shop" });`,
    });
    expect(analyse(custom, custom)[0]).toMatchObject({ kind: "app", name: "Shop", owner: "Acme Team" });
    // one app per project, whichever way it is written
    const both = project({ "src/a.ts": imports.replace("app,", "app, meta,") + `app({ name: "one" });\nmeta({ appName: "two" });` });
    expect(problemsOf(both).some((p) => /app\(\) can only be called once per project/.test(p))).toBe(true);
  });

  test("reads lifecycle and tier of app", () => {
    const root = project({ "src/a.ts": imports + `app({ name: "App", lifecycle: "production", tier: "1" });` });
    expect(analyse(root, root)[0]).toMatchObject({ kind: "app", lifecycle: "production", tier: "1" });
  });

  test("reads technology and kind of app", () => {
    const root = project({ "src/a.ts": imports + `app({ name: "App", technology: "Bun", kind: AppKind.Database });` });
    expect(analyse(root, root)[0]).toMatchObject({ kind: "app", tech: "Bun", appKind: "Database" });
  });

  test("a kind that is not an AppKind member is an error", () => {
    const root = project({ "src/a.ts": imports + `app({ name: "App", kind: "Database" });` });
    expect(problemsOf(root)[0]).toMatch(/^src\/a\.ts:2:\d+ 'kind' must be a AppKind member/);
  });

  test("reads tags (ADR029): lowercased, trimmed, sorted, no duplicates, on every annotation", () => {
    const root = project({
      "src/a.ts": `import { Collaborator, Important, app, Responsibility, User } from "@haya/annotations";\n` +
        `app({ name: "App", system: "Sys", tags: ["Payments", "pci"] });
@Responsibility({ description: "R", tags: [" PCI ", "card", "pci", ""] })
@Important({ description: "I", tags: ["legacy"] })
@Collaborator({ name: "Other", tags: ["external"] })
@User("Customer", { tags: ["web"] })
export class Thing {}`,
    });
    const ds = analyse(root, root);
    const by = (kind: string) => ds.filter((d) => d.kind === kind);
    expect(by("app")[0]).toMatchObject({ tags: ["payments", "pci"].sort() });
    expect(by("responsibility")[0]).toMatchObject({ tags: ["card", "pci"] });
    expect(by("important")[0]).toMatchObject({ tags: ["legacy"] });
    expect(by("collaborator").map((d) => (d as { tags: string[] }).tags)).toEqual([["external"], ["web"]]);
  });

  test("tags in a define* default are applied, and a usage site that writes tags replaces them", () => {
    const root = project({
      "src/a.ts": `import { defineApp, defineCollaborator, defineImportant, defineResponsibility, defineUser } from "@haya/annotations";
export const Pci = defineResponsibility({ tags: ["PCI", "payments"] });
export const Legacy = defineImportant({ tags: ["legacy"] });
export const CallsDb = defineCollaborator({ name: "Db", tags: ["storage"] });
export const Shopper = defineUser({ name: "Shopper", tags: ["web"] });
export const MyApp = defineApp({ name: "App", system: "Sys", tags: ["default-app"] });
MyApp({ tags: ["own-app"] });
@Pci({ description: "default tags" })
@Legacy({ description: "why" })
@CallsDb()
@Shopper()
export class A {}
@Pci({ description: "own tags", tags: ["card"] })
@CallsDb({ tags: [] })
export class B {}`,
    });
    const ds = analyse(root, root);
    const tags = (kind: string, componentName?: string) =>
      ds.filter((d) => d.kind === kind && (componentName === undefined || (d as { componentName: string }).componentName === componentName)).map((d) => (d as { tags: string[] }).tags);
    expect(tags("responsibility", "A")).toEqual([["payments", "pci"]]);
    expect(tags("responsibility", "B")).toEqual([["card"]]);
    expect(tags("important")).toEqual([["legacy"]]);
    expect(tags("collaborator", "A")).toEqual([["storage"], ["web"]]);
    expect(tags("collaborator", "B")).toEqual([[]]);
    expect(tags("app")).toEqual([["own-app"]]);
  });

  test("reads responsibilities (ADR045) on @Collaborator, @User and @Important, as written", () => {
    const root = project({
      "src/a.ts": imports.replace("Important,", "Important, User,") +
        `app({ name: "App", system: "Sys" });
@Important({ description: "I", responsibilities: ["Takes orders", "Bills"] })
@Collaborator({ name: "Db", responsibilities: ["Takes orders"] })
@User("Customer", { responsibilities: ["Bills"] })
@Collaborator({ name: "Plain" })
export class A {}`,
    });
    const ds = analyse(root, root);
    const by = (kind: string) => ds.filter((d) => d.kind === kind) as unknown as { name?: string; responsibilities: string[] }[];
    expect(by("important")[0].responsibilities).toEqual(["Takes orders", "Bills"]);
    expect(by("collaborator").map((d) => [d.name, d.responsibilities])).toEqual([["Db", ["Takes orders"]], ["Customer", ["Bills"]], ["Plain", []]]);
  });

  test("responsibilities in a define* default are applied, and a usage site that writes them replaces the list", () => {
    const root = project({
      "src/a.ts": `import { defineCollaborator, defineImportant, defineUser } from "@haya/annotations";
export const CallsDb = defineCollaborator({ name: "Db", responsibilities: ["Stores"] });
export const Core = defineImportant({ responsibilities: ["Stores"] });
export const Shopper = defineUser({ name: "Shopper", responsibilities: ["Stores"] });
@CallsDb()
@Core({ description: "default" })
@Shopper()
export class A {}
@CallsDb({ responsibilities: ["Bills"] })
@Core({ description: "own", responsibilities: [] })
@Shopper({ responsibilities: ["Bills"] })
export class B {}`,
    });
    const ds = analyse(root, root);
    const rs = (kind: string, c?: string) =>
      ds.filter((d) => d.kind === kind && (d as { componentName: string }).componentName === c).map((d) => (d as unknown as { responsibilities: string[] }).responsibilities);
    expect(rs("collaborator", "A")).toEqual([["Stores"], ["Stores"]]);
    expect(rs("collaborator", "B")).toEqual([["Bills"], ["Bills"]]);
    expect(rs("important", "A")).toEqual([["Stores"]]);
    expect(rs("important", "B")).toEqual([[]]);
  });

  test("responsibilities must be an array literal of static strings", () => {
    const root = project({ "src/a.ts": imports + `@Collaborator({ name: "Db", responsibilities: "Stores" })\nexport class A {}` });
    expect(problemsOf(root)[0]).toMatch(/'responsibilities' must be an array literal of strings/);
  });

  test("tags must be an array literal of static strings", () => {
    const root = project({
      "src/a.ts": imports + `const t = "x";\n@Responsibility({ description: "R", tags: [t] })\nexport class A {}\n@Responsibility({ description: "R", tags: "pci" })\nexport class B {}`,
    });
    expect(problemsOf(root).length).toBe(2);
  });

  test("reads the description and app of @Important", () => {
    const root = project({ "src/a.ts": imports + `@Important({ description: "Core rule", app: "Web" })\nexport class Rule {}` });
    expect(analyse(root, root)[0]).toEqual({ kind: "important", description: "Core rule", componentName: "Rule", componentSource: "src/a.ts", tags: [], app: "Web", responsibilities: [], project: "." });
  });

  test("a custom important applies its defaults", () => {
    const root = project({
      "src/a.ts": definers + `export const Key = defineImportant({ description: "Key class" });\n@Key()\nexport class A {}\n@Key({ description: "Other" })\nexport class B {}`,
    });
    const ds = analyse(root, root);
    expect(ds.map((d) => d.kind)).toEqual(["important", "important"]);
    expect(ds.map((d) => (d as { description: string }).description)).toEqual(["Key class", "Other"]);
  });

  test("orders responsibilities, then collaborators, then importants, then app; files by path; repeated decorators in source order", () => {
    const root = project({
      "src/b.ts": imports + `@Collaborator({ name: "B1" })\n@Collaborator({ name: "B2" })\n@Responsibility({ description: "rb" })\nexport class B {}\n@Important({ description: "ib" })\nexport class B2 {}`,
      "src/a.ts": imports + `app({ name: "M" });\n@Responsibility({ description: "ra" })\nexport class A {}\n@Collaborator({ name: "A1" })\nexport class A2 {}\n@Important({ description: "ia" })\nexport class A3 {}`,
    });
    const ds = analyse(root, root);
    const label = (d: DescriptorInfo) => (d.kind === "responsibility" ? `R:${d.description}` : d.kind === "collaborator" ? `C:${d.name}` : d.kind === "important" ? `I:${d.description}` : `M:${d.name}`);
    expect(ds.map(label)).toEqual(["R:ra", "R:rb", "C:A1", "C:B1", "C:B2", "I:ia", "I:ib", "M:M"]);
  });

  test("resolves by symbol: import aliases and namespace imports work, same-named functions elsewhere are ignored", () => {
    const root = project({
      "src/fake.ts": `export const Responsibility = (_o: { description: string }) => (_t: unknown, _c: unknown) => {};`,
      "src/a.ts": `import { Responsibility as R } from "@haya/annotations";\nimport * as haya from "@haya/annotations";
@R({ description: "aliased" })
export class A {}
@haya.Collaborator({ name: "ns" })
export class B {}`,
      "src/b.ts": `import { Responsibility } from "./fake.ts";\n@Responsibility({ description: "not haya" })\nexport class C {}`,
    });
    const ds = analyse(root, root);
    expect(ds.map((d) => d.kind === "responsibility" ? d.description : d.kind === "collaborator" ? d.name : "")).toEqual(["aliased", "ns"]);
  });

  test("ComponentSource is relative to the current directory with forward slashes", () => {
    const root = project({ "src/deep/x.ts": imports + `@Responsibility({ description: "r" })\nexport class X {}` });
    expect(analyse(root, root)[0]).toMatchObject({ componentSource: "src/deep/x.ts" });
    expect(analyse(root, join(root, "src"))[0]).toMatchObject({ componentSource: "deep/x.ts" });
  });

  test("accepts a tsconfig.json path as well as a directory", () => {
    const root = project({ "src/a.ts": imports + `@Responsibility({ description: "r" })\nexport class A {}` });
    expect(analyse(join(root, "tsconfig.json"), root)).toHaveLength(1);
  });

  test("returns nothing when there are no annotations", () => {
    const root = project({ "src/a.ts": `export class A {}` });
    expect(analyse(root, root)).toEqual([]);
  });
});

describe("non-static values", () => {
  test("identifier, template substitution and computed enum are reported with file and line", () => {
    const root = project({
      "src/a.ts":
        imports +
        `const text = "x";
@Responsibility({ description: text })
export class A {}
@Collaborator({ name: \`a\${text}\` })
export class B {}
const dir = Direction.Upstream;
@Collaborator({ name: "c", direction: dir })
export class C {}`,
    });
    const problems = problemsOf(root);
    expect(problems).toHaveLength(3);
    expect(problems[0]).toMatch(/^src\/a\.ts:3:32 'description' must be a string literal/);
    expect(problems[1]).toMatch(/^src\/a\.ts:5:23 'name' must be a string literal/);
    expect(problems[2]).toMatch(/^src\/a\.ts:8:39 'direction' must be a Direction member/);
  });

  test("spread, shorthand, computed names, non-object arguments and unknown options are errors", () => {
    const root = project({
      "src/a.ts":
        imports +
        `const o = { description: "x" };
const description = "x";
@Responsibility({ ...o })
export class A {}
@Responsibility({ description })
export class B {}
@Responsibility(o)
export class C {}
@Responsibility({ descripton: "typo" })
export class D {}
@Responsibility
export class E {}`,
    });
    const problems = problemsOf(root);
    expect(problems.map((p) => p.replace(/^src\/a\.ts:/, ""))).toEqual([
      expect.stringMatching(/^4:\d+ @Responsibility options cannot use spread/),
      expect.stringMatching(/^6:\d+ @Responsibility options must be written as 'name: value'/),
      expect.stringMatching(/^8:\d+ @Responsibility options must be an object literal/),
      expect.stringMatching(/^10:\d+ Unknown option 'descripton' for @Responsibility/),
      expect.stringMatching(/^12:\d+ @Responsibility must be called with an options object/),
    ]);
  });

  test("a string where an enum is expected is rejected", () => {
    const root = project({ "src/a.ts": imports + `// @ts-ignore\n@Collaborator({ name: "a", relationship: "External" })\nexport class A {}` });
    expect(problemsOf(root)[0]).toMatch(/^src\/a\.ts:3:\d+ 'relationship' must be a Relationship member/);
  });
});

describe("app", () => {
  test("must be top level and called once", () => {
    const root = project({
      "src/a.ts": imports + `app({ name: "one" });\napp({ name: "two" });\nfunction f() { app({ name: "nested" }); }`,
    });
    const problems = problemsOf(root);
    expect(problems.some((p) => /^src\/a\.ts:4:\d+ app\(\) must be a top-level statement/.test(p))).toBe(true);
    expect(problems.some((p) => /^src\/a\.ts:3:\d+ app\(\) can only be called once per project/.test(p))).toBe(true);
  });
});

describe("input", () => {
  test("missing path and directory without tsconfig.json", () => {
    const root = project({});
    expect(() => analyse("nope", root)).toThrow(/Not found/);
    const empty = mkdtempSync(join(tmpdir(), "haya-empty-"));
    roots.push(empty);
    expect(() => analyse(empty, empty)).toThrow(/No tsconfig\.json/);
  });
});

// Annotations split over several packages: `api` holds app() and a @Responsibility, `adapters` a @Collaborator.
describe("multiple packages", () => {
  const compilerOptions = { target: "ES2022", module: "ESNext", moduleResolution: "bundler", allowImportingTsExtensions: true, strict: true };
  const adapterSource =
    imports + `@Collaborator({ name: "Visa", relationship: Relationship.External })\nexport class VisaAdapter {}\n`;
  const apiSource = (from: string) =>
    imports +
    `import { VisaAdapter } from "${from}";
app({ name: "PaymentsApi" });
@Responsibility({ description: "Orchestrates payments" })
export class PayUsecase { adapter = new VisaAdapter(); }\n`;

  /** A monorepo with `adapters` and `api` packages. `link` decides how `api` reaches `adapters`. */
  const monorepo = (link: "relative" | "workspace" | "references" | "root"): string => {
    const root = mkdtempSync(join(tmpdir(), "haya-monorepo-"));
    roots.push(root);
    mkdirSync(join(root, "node_modules/@haya"), { recursive: true });
    symlinkSync(annotations, join(root, "node_modules/@haya/annotations"));
    const write = (name: string, text: string) => {
      mkdirSync(dirname(join(root, name)), { recursive: true });
      writeFileSync(join(root, name), text);
    };
    write("adapters/package.json", '{"name":"@acme/adapters","type":"module","main":"./src/index.ts","types":"./src/index.ts"}');
    write("adapters/src/index.ts", adapterSource);
    write("api/package.json", '{"name":"@acme/api","type":"module"}');
    const from = link === "relative" ? "../../adapters/src/index.ts" : "@acme/adapters";
    write("api/src/main.ts", apiSource(from));
    if (link === "workspace" || link === "references") {
      mkdirSync(join(root, "node_modules/@acme"), { recursive: true });
      symlinkSync(join(root, "adapters"), join(root, "node_modules/@acme/adapters"));
    }
    if (link === "references") {
      write("adapters/tsconfig.json", JSON.stringify({ compilerOptions: { ...compilerOptions, composite: true, emitDeclarationOnly: true, declaration: true, outDir: "dist" }, include: ["src"] }));
      write("api/tsconfig.json", JSON.stringify({ compilerOptions: { ...compilerOptions, noEmit: true }, include: ["src"], references: [{ path: "../adapters" }] }));
    } else {
      write("api/tsconfig.json", JSON.stringify({ compilerOptions: { ...compilerOptions, noEmit: true }, include: ["src"] }));
    }
    if (link === "root") {
      write("tsconfig.json", JSON.stringify({ compilerOptions: { ...compilerOptions, noEmit: true }, include: ["api/src", "adapters/src"] }));
    }
    return root;
  };
  const names = (d: DescriptorInfo[]) => d.flatMap((x) => (x.kind === "app" || x.kind === "system" ? [] : [x.componentName])).sort();

  test("collaborator in another package is found via a relative import", () => {
    const root = monorepo("relative");
    const found = analyse(join(root, "api"), root);
    expect(names(found)).toEqual(["PayUsecase", "VisaAdapter"]);
    expect(found.filter((x) => x.kind === "app")).toHaveLength(1);
  });

  test("collaborator in another package is found when one tsconfig covers both", () => {
    const root = monorepo("root");
    expect(names(analyse(root, root))).toEqual(["PayUsecase", "VisaAdapter"]);
  });

  test("collaborator in a workspace package imported by name is found", () => {
    const root = monorepo("workspace");
    expect(names(analyse(join(root, "api"), root))).toEqual(["PayUsecase", "VisaAdapter"]);
  });

  test("collaborator in a project-referenced package is found", () => {
    const root = monorepo("references");
    expect(names(analyse(join(root, "api"), root))).toEqual(["PayUsecase", "VisaAdapter"]);
  });
});

describe("custom annotations with defaults", () => {
  test("a custom collaborator applies its defaults and usage-site options override them", () => {
    const root = project({
      "src/a.ts":
        definers +
        `export const CallsPayments = defineCollaborator({ name: "Payments", protocol: "gRPC", system: "Acme", direction: Direction.Upstream, relationship: Relationship.External });
@CallsPayments({ dataDescription: "charge" })
export class OrderService {}
@CallsPayments({ name: "Refunds", direction: Direction.Downstream })
export class RefundService {}`,
    });
    const ds = analyse(root, root);
    expect(ds[0]).toMatchObject({
      kind: "collaborator", name: "Payments", protocol: "gRPC", system: "Acme", direction: "Upstream",
      relationship: "External", dataDescription: "charge", componentName: "OrderService",
    });
    expect(ds[1]).toMatchObject({ name: "Refunds", protocol: "gRPC", direction: "Downstream", componentName: "RefundService" });
  });

  test("the options argument can be left out when the defaults cover what is required", () => {
    const root = project({
      "src/a.ts": definers + `export const CallsPayments = defineCollaborator({ name: "Payments" });\n@CallsPayments()\nexport class A {}`,
    });
    expect(analyse(root, root)[0]).toMatchObject({ kind: "collaborator", name: "Payments", componentName: "A" });
  });

  test("a custom responsibility applies its defaults", () => {
    const root = project({
      "src/a.ts": definers + `export const UseCase = defineResponsibility({ description: "Place orders" });\n@UseCase()\nexport class A {}\n@UseCase({ description: "Other" })\nexport class B {}`,
    });
    const ds = analyse(root, root);
    expect(ds.map((d) => (d as { description: string }).description)).toEqual(["Place orders", "Other"]);
  });

  test("a custom app applies its defaults and counts as the one app of the project", () => {
    const root = project({
      "src/a.ts":
        definers +
        `export const acmeApp = defineApp({ owner: "Acme Team", system: "Acme", kind: AppKind.Api, technology: "Bun" });
acmeApp({ name: "Shop" });`,
    });
    expect(analyse(root, root)).toEqual([
      { kind: "app", name: "Shop", description: "", system: "Acme", repository: "", owner: "Acme Team", tech: "Bun", appKind: "Api", lifecycle: "", tier: "", tags: [], project: "." },
    ]);
    const two = project({
      "src/a.ts": definers + `export const acmeApp = defineApp({ owner: "Acme Team" });\nacmeApp({ name: "one" });\napp({ name: "two" });`,
    });
    expect(problemsOf(two).some((p) => /^src\/a\.ts:4:\d+ app\(\) can only be called once per project/.test(p))).toBe(true);
  });

  test("a custom annotation defined in another file is found through an import (and an alias)", () => {
    const root = project({
      "src/annotations.ts": definers + `export const CallsPayments = defineCollaborator({ name: "Payments", protocol: "gRPC" });`,
      "src/a.ts": `import { CallsPayments as Pays } from "./annotations";\n@Pays({ dataDescription: "charge" })\nexport class A {}`,
    });
    expect(analyse(root, root)[0]).toMatchObject({ name: "Payments", protocol: "gRPC", dataDescription: "charge", componentName: "A" });
  });

  test("a custom annotation defined in another package is found by name", () => {
    const root = project({
      "src/a.ts": `import { CallsPayments } from "@acme/annotations";\n@CallsPayments({ dataDescription: "charge" })\nexport class A {}`,
    });
    // a linked workspace package: its real folder is outside node_modules, so its source is analysed
    const real = mkdtempSync(join(tmpdir(), "haya-acme-"));
    roots.push(real);
    mkdirSync(join(real, "node_modules/@haya"), { recursive: true });
    symlinkSync(annotations, join(real, "node_modules/@haya/annotations"));
    writeFileSync(join(real, "package.json"), '{"name":"@acme/annotations","type":"module","main":"./index.ts","types":"./index.ts"}');
    writeFileSync(join(real, "index.ts"), `import { defineCollaborator } from "@haya/annotations";\nexport const CallsPayments = defineCollaborator({ name: "Payments", system: "Acme" });`);
    mkdirSync(join(root, "node_modules/@acme"), { recursive: true });
    symlinkSync(real, join(root, "node_modules/@acme/annotations"));
    expect(analyse(root, root)[0]).toMatchObject({ name: "Payments", system: "Acme", dataDescription: "charge", componentName: "A" });
  });

  test("non-static defaults are reported once, at the define call", () => {
    const root = project({
      "src/a.ts": definers + `const name = "x";\nexport const C = defineCollaborator({ name: name });\n@C()\nexport class A {}\n@C()\nexport class B {}`,
    });
    const problems = problemsOf(root);
    expect(problems).toHaveLength(1);
    expect(problems[0]).toMatch(/^src\/a\.ts:3:\d+ 'name' must be a string literal/);
  });

  test("a wrapper that is not a define* call is ignored, as before", () => {
    const root = project({
      "src/a.ts": imports + `export const Mine = (o: { name: string }) => Collaborator({ name: o.name });\n@Mine({ name: "X" })\nexport class A {}`,
    });
    expect(analyse(root, root)).toEqual([]);
  });
});

describe("analyseWithMembers", () => {
  const source =
    imports +
    `class Base { inherited(): void {} }
export class Repo {}
@Responsibility({ description: "Takes payments" })
export class Payments extends Base {
  constructor(repo: Repo, name: string);
  constructor(repo: Repo);
  constructor(private readonly repo: Repo, public label?: string) { super(); }
  count = 0;
  #secret = 1;
  private hidden = 2;
  protected guarded = 3;
  static create(repo: Repo): Payments { return new Payments(repo); }
  get total(): number { return 0; }
  set total(v: number) {}
  pay(id: string): void;
  pay(order: Repo, amount: number): Promise<boolean>;
  pay(a: unknown, b?: number): unknown { return a ?? b; }
  async refund(id: string) { return id.length > 0; }
  private quiet(): void {}
  protected guardedMethod(): void {}
  #hush(): void {}
  toString(): string { return ""; }
  valueOf(): number { return 0; }
}
export class NotAnnotated { constructor(repo: Repo) {} }`;

  test("collects nothing without members", () => {
    const root = project({ "src/a.ts": source });
    expect(analyse(root, root).map((d) => d.kind)).toEqual(["responsibility"]);
  });

  test("collects public constructors and members of annotated classes only", () => {
    const root = project({ "src/a.ts": source });
    const { descriptors, components } = analyseWithMembers(root, root);
    expect(descriptors.map((d) => d.kind)).toEqual(["responsibility"]);
    expect(components.map((c) => c.name)).toEqual(["Payments"]);
    const [p] = components;
    expect(p.source).toBe("src/a.ts");
    // the overloads, not the implementation; parameter properties are parameters
    expect(p.constructors).toEqual([
      [{ name: "repo", type: "Repo" }, { name: "name", type: "string" }],
      [{ name: "repo", type: "Repo" }],
    ]);
    const members = p.members.map((m) => [m.kind, m.name, m.type, m.parameters.map((x) => `${x.name}: ${x.type}`).join(", ")]);
    expect(members).toEqual([
      ["Property", "count", "number", ""],
      ["Property", "total", "number", ""],
      ["Method", "create", "Payments", "repo: Repo"],
      ["Method", "pay", "void", "id: string"],
      ["Method", "pay", "Promise<boolean>", "order: Repo, amount: number"],
      ["Method", "refund", "Promise<boolean>", "id: string"],
      // a public parameter property is a property of the class
      ["Property", "label", "string | undefined", ""],
    ]);
  });
});

// ADR018: the type graph is built here, the walk is Haya.Core's (`Dependencies.attach`), shared with .NET.
describe("dependencies", () => {
  /** Each component's dependencies as `from -> to [via]`, after the shared walk. */
  const depsOf = (root: string): string[] => {
    const a = analyseWithMembers(root, root);
    const app = toFableApp(a.descriptors, a.components, a.typeGraph);
    return Array.from(app.Components).flatMap((c) =>
      Array.from(c.Dependencies).map((d) => `${c.Name} -> ${d.Name} [${Array.from(d.Via).join(", ")}]`),
    );
  };
  const r = (name: string) => `@Responsibility({ description: "${name}" })\n`;

  test("no type graph without members", () => {
    const root = project({ "src/a.ts": imports + r("A") + "export class A { b?: B }\n" + r("B") + "export class B {}" });
    const a = analyseWithMembers(root, root);
    expect(a.typeGraph.nodes.length).toBeGreaterThan(0);
    // `analyse` (below members) does no type graph work: it has no place to put one
    expect(analyse(root, root).length).toBe(2);
  });

  test("direct, through unannotated classes, and stopping at the first annotated class", () => {
    const root = project({
      "src/a.ts":
        imports +
        r("Controller") + "export class Controller { constructor(private s: PaymentService) {} }\n" +
        "export class PaymentService { constructor(private g: CardGateway) {} retry(): void {} }\n" +
        "export class CardGateway { constructor(private v: Visa) {} again(s: PaymentService): void { s.retry(); } }\n" +
        r("Visa") + "export class Visa { constructor(private b: Bank) {} }\n" +
        r("Bank") + "export class Bank {}",
    });
    expect(depsOf(root)).toEqual(["Controller -> Visa [PaymentService, CardGateway]", "Visa -> Bank []"]);
  });

  test("a local type alias is followed to the classes it names, also through another alias and a union", () => {
    const root = project({
      "src/a.ts":
        imports +
        "export type Gate = CardGateway;\nexport type Either = Gate | Visa;\n" +
        r("Entry") + "export class Entry { constructor(private g: Gate, private e: Either) {} }\n" +
        r("CardGateway") + "export class CardGateway {}\n" +
        r("Visa") + "export class Visa {}",
    });
    expect(depsOf(root).sort()).toEqual(["Entry -> CardGateway []", "Entry -> Visa []"]);
  });

  test("a cyclic type alias does not loop", () => {
    const root = project({
      "src/a.ts": imports + "export type Loop = Loop[] | Card;\n" + r("Entry") + "export class Entry { l?: Loop }\n" + r("Card") + "export class Card {}",
    });
    expect(depsOf(root)).toEqual(["Entry -> Card []"]);
  });

  test("an interface reaches its implementation; implementing it does not link siblings", () => {
    const root = project({
      "src/a.ts":
        imports +
        r("Entry") + "export class Entry { constructor(private f: IFlow) {} run() { return this.f.start(); } }\n" +
        "export interface IFlow { start(): void }\n" +
        r("CardFlow") + "export class CardFlow implements IFlow { constructor(private u: Usecase) {} start() {} }\n" +
        "export class CashFlow implements IFlow { constructor(private t: Till) {} start() {} }\n" +
        r("Usecase") + "export class Usecase {}\n" +
        r("Till") + "export class Till {}",
    });
    expect(depsOf(root).sort()).toEqual(["CardFlow -> Usecase []", "Entry -> CardFlow [IFlow]", "Entry -> Till [IFlow, CashFlow]"]);
  });

  test("new, static calls, generic arguments, returns and member access; never itself; decorators and lib types ignored", () => {
    const root = project({
      "src/a.ts":
        imports +
        r("A") +
        "export class A {\n" +
        "  self?: A;\n" +
        "  list: Map<string, ByGeneric> = new Map();\n" +
        "  make() { return new ByNew(); }\n" +
        "  go() { ByStatic.go(); }\n" +
        "  get(): Promise<ByReturn> { return Promise.reject(); }\n" +
        "  call(h: Holder) { h.inner.hit(); }\n" +
        "}\n" +
        "export class ByGeneric {}\nexport class ByNew {}\nexport class ByStatic { static go() {} }\nexport class ByReturn {}\n" +
        "export class Holder { inner = new Inner(); }\nexport class Inner { hit() {} }\n" +
        r("Lib") + "export class Lib { p: Promise<void> = Promise.resolve(); }",
    });
    const a = analyseWithMembers(root, root);
    const nodeName = new Map(a.typeGraph.nodes.map((n) => [n.key, n.name]));
    const fromA = a.typeGraph.edges.filter((e) => nodeName.get(e.from) === "A").map((e) => nodeName.get(e.to)).filter((x) => x !== undefined);
    for (const t of ["ByGeneric", "ByNew", "ByStatic", "ByReturn", "Holder", "Inner"]) expect(fromA).toContain(t);
    expect(depsOf(root)).toEqual([]);
  });

  test("the example's dependencies match the .NET example", () => {
    const root = resolve(import.meta.dir, "../../../examples/typescript/example");
    expect(depsOf(root).sort()).toEqual([
      "CreditCardPaymentUsecase -> PaymentEventPublisher []",
      "CreditCardPaymentUsecase -> ShippingService []",
      "CreditCardPaymentUsecase -> VisaPaymentService [CardGateway]",
      "CustomerPayment -> CreditCardPaymentUsecase [IPaymentFlow, CardPaymentFlow]",
      "PaymentCompletedListener -> ReceiptSender []",
      "PaymentsController -> CreditCardPaymentUsecase []",
      "PaymentsController -> VisaPaymentService [PaymentService, CardGateway]",
    ]);
  });
});

describe("several apps (ADR027)", () => {
  const appImports = `import { App, AppKind, Collaborator, Responsibility, app } from "@haya/annotations";\n`;
  const appsOf = (root: string) => toFableApps(analyseAll(root, root, false));
  const appNames = (root: string) => appsOf(root).apps.map((a) => (a.Info === undefined ? "" : unwrapOption(a.Info).Name));

  test("@App on a class declares an app, and the class is a component of it", () => {
    const root = project({
      "src/main.ts": appImports + `@App({ name: "Shop", system: "Sys", kind: AppKind.Api })\nexport class Main {}\n@Responsibility({ description: "Sells" })\nexport class Sales {}`,
    });
    const ds = analyse(root, root);
    expect(ds.filter((d) => d.kind === "app")).toMatchObject([{ name: "Shop", system: "Sys", appKind: "Api", project: "." }]);
    // the entry point carries no responsibility or collaborator: only Sales is a class of the app
    expect(ds.flatMap((d) => (d.kind === "app" || d.kind === "system" ? [] : [d.componentName]))).toEqual(["Sales"]);
    const { apps, diagnostics } = appsOf(root);
    expect(diagnostics).toEqual([]);
    expect(apps).toHaveLength(1);
  });

  test("a package with its own package.json is its own project", () => {
    const root = project({
      "src/api/main.ts": appImports + `@App({ name: "Api" })\nexport class Main {}\n@Responsibility({ description: "Serves" })\nexport class Serve {}`,
      "src/worker/package.json": '{"name":"worker"}',
      "src/worker/main.ts": appImports + `@App({ name: "Worker" })\nexport class Main {}\n@Responsibility({ description: "Works" })\nexport class Work {}`,
    });
    const ds = analyse(root, root);
    expect(ds.filter((d) => d.kind === "responsibility").map((d) => [d.componentName, d.project])).toEqual([["Serve", "."], ["Work", "src/worker"]]);
    const { apps, diagnostics } = appsOf(root);
    expect(diagnostics).toEqual([]);
    expect(appNames(root)).toEqual(["Api", "Worker"]);
    expect(apps.map((a) => Array.from(a.Responsibilities).map((r) => r.ComponentName))).toEqual([["Serve"], ["Work"]]);
  });

  test("a package without an app joins the only app of the project", () => {
    const root = project({
      "src/main.ts": appImports + `@App({ name: "Api" })\nexport class Main {}`,
      "src/lib/package.json": '{"name":"lib"}',
      "src/lib/gateway.ts": appImports + `@Collaborator({ name: "Visa" })\nexport class VisaGateway {}`,
    });
    const { apps, diagnostics } = appsOf(root);
    expect(diagnostics).toEqual([]);
    expect(apps).toHaveLength(1);
    expect(Array.from(apps[0].Collaborators).map((c) => c.Name)).toEqual(["Visa"]);
  });

  test("several apps in one package: an explicit app option places a class, an unplaced one is a warning", () => {
    const root = project({
      "src/main.ts":
        appImports +
        `@App({ name: "Api" })\nexport class ApiMain {}\n@App({ name: "Worker" })\nexport class WorkerMain {}
@Responsibility({ description: "Serves", app: "Api" })\nexport class Serve {}
@Responsibility({ description: "Works", app: "Worker" })\nexport class Work {}
@Responsibility({ description: "Lost" })\nexport class Lost {}`,
    });
    const { apps, diagnostics } = appsOf(root);
    expect(apps.map((a) => Array.from(a.Responsibilities).map((r) => r.ComponentName))).toEqual([["Serve"], ["Work"]]);
    expect(diagnostics).toHaveLength(1);
    expect(diagnostics[0].isError).toBe(false);
    expect(diagnostics[0].message).toMatch(/Lost is left out.*declares several apps \('Api', 'Worker'\)/);
  });

  test("a collaborator of kind Person is a user too, with the direction and system it says; Agent and MobileApp stay applications", () => {
    const root = project({
      "src/main.ts":
        `import { App, AppKind, Collaborator, Direction, User } from "@haya/annotations";
@App({ name: "Shop", system: "Sys" })
@User("Customer", { description: "Pays" })
export class Main {}
@User("Support Agent", { kind: AppKind.Agent })
@Collaborator({ name: "Pager", kind: AppKind.Person, direction: Direction.Downstream, system: "Ops" })
@Collaborator({ name: "Shopper App", kind: AppKind.MobileApp })
export class Screen {}`,
    });
    const { apps, diagnostics } = appsOf(root);
    expect(diagnostics.filter((d) => d.isError)).toEqual([]);
    const collaborators = Array.from(apps[0].Collaborators);
    expect(collaborators.filter((c) => c.User).map((c) => c.Name)).toEqual(["Customer", "Support Agent", "Pager"]);
    const pager = collaborators.find((c) => c.Name === "Pager")!;
    expect(pager.Direction).toBe(2); // downstream (2), as written
    expect(collaborators.find((c) => c.Name === "Shopper App")!.User).toBe(false);
  });

  test("two apps with the same name are an error", () => {
    const root = project({
      "src/main.ts": appImports + `@App({ name: "Api" })\nexport class One {}\n@App({ name: "api" })\nexport class Two {}`,
    });
    const { diagnostics } = appsOf(root);
    expect(diagnostics.filter((d) => d.isError).map((d) => d.message)).toEqual(["The app 'api' is declared twice in ."]);
  });

  test("the top-level app() can be written once per package, @App as often as there are apps", () => {
    const root = project({
      "src/a.ts": appImports + `app({ name: "One" });`,
      "src/b.ts": appImports + `app({ name: "Two" });`,
    });
    expect(problemsOf(root).some((p) => /^src\/b\.ts:2:\d+ app\(\) can only be called once per project/.test(p))).toBe(true);
  });

  describe("a class that names no app is placed by what reaches it", () => {
    const imports = `import { App, Important, Responsibility, User } from "@haya/annotations";\n`;
    const shop = (extra: string) =>
      project({
        "src/shop.ts":
          imports +
          `@App({ name: "Web", system: "Shop" })\n@User("Customer", { description: "Buys", dataDescription: "Browses" })\nexport class WebApp {}\n` +
          `@App({ name: "Jobs", system: "Shop" })\nexport class JobsApp {}\n` +
          extra,
      });
    const responsibilities = (a: { Responsibilities: Iterable<{ ComponentName: string }> }) =>
      Array.from(a.Responsibilities).map((r) => r.ComponentName).sort();
    const appByName = (apps: { Info?: unknown }[], name: string) => apps.find((a) => (unwrapOption(a.Info as { Name: string } | undefined) as { Name: string }).Name === name)!;

    test.each([false, true])("through classes without attributes, and a user on an App class, with members %p", (members) => {
      const root = shop(
        `@Responsibility({ app: "Web", description: "Takes orders" })\nexport class Orders { constructor(private p: Pricing) {} }\n` +
          `export class Pricing { constructor(private t: TaxTable) {} }\n` +
          `export class TaxTable { constructor(private l: Ledger) {} }\n` +
          `@Responsibility({ description: "Keeps the books" })\nexport class Ledger {}\n` +
          `@Responsibility({ description: "Nobody uses it" })\nexport class Orphan {}\n`,
      );
      const { apps, diagnostics } = toFableApps(analyseAll(root, root, members));
      const web = appByName(apps as never, "Web") as never as (typeof apps)[number];
      const jobs = appByName(apps as never, "Jobs") as never as (typeof apps)[number];
      expect(responsibilities(web)).toEqual(["Ledger", "Orders"]);
      expect(responsibilities(jobs)).toEqual([]);
      expect(diagnostics.map((d) => d.message).filter((m) => m.includes("Orphan is left out"))).toHaveLength(1);
      expect(diagnostics).toHaveLength(1);
      // the user on the App class goes with that class's own app although the package declares two
      expect(Array.from(web.Collaborators).map((c) => c.Name)).toEqual(["Customer"]);
      if (members) {
        expect(Array.from(web.Components).map((c) => c.Name).sort()).toEqual(["Ledger", "Orders", "WebApp"]);
        expect(Array.from(jobs.Components).map((c) => c.Name)).toEqual(["JobsApp"]);
      } else {
        expect(Array.from(web.Components)).toEqual([]);
      }
    });

    test("an @Important-only class is annotated and placed by reachability", () => {
      const root = shop(
        `@Responsibility({ app: "Web", description: "Takes orders" })\nexport class Orders { constructor(private r: Rules) {} }\n` +
          `@Important({ description: "Prices everything" })\nexport class Rules {}\n`,
      );
      const { apps, diagnostics } = toFableApps(analyseAll(root, root, true));
      expect(diagnostics).toEqual([]);
      const web = appByName(apps as never, "Web") as never as (typeof apps)[number];
      const jobs = appByName(apps as never, "Jobs") as never as (typeof apps)[number];
      expect(Array.from(web.Importants).map((i) => i.ComponentName)).toEqual(["Rules"]);
      expect(Array.from(jobs.Importants)).toEqual([]);
      expect(Array.from(web.Components).map((c) => c.Name).sort()).toEqual(["Orders", "Rules", "WebApp"]);
    });

    test("a class reached by two apps belongs to both, and a cycle is walked once", () => {
      const root = shop(
        `@Responsibility({ app: "Web", description: "Takes orders" })\nexport class Orders { constructor(private a: Audit) {} }\n` +
          `@Responsibility({ app: "Jobs", description: "Sends mail" })\nexport class Mailer { constructor(private a: Audit) {} }\n` +
          `@Responsibility({ description: "Records" })\nexport class Audit { constructor(private o: Other) {} }\n` +
          `@Responsibility({ description: "Other" })\nexport class Other { constructor(private a: Audit) {} }\n`,
      );
      const { apps, diagnostics } = toFableApps(analyseAll(root, root, false));
      expect(diagnostics).toEqual([]);
      expect(responsibilities(appByName(apps as never, "Web") as never)).toEqual(["Audit", "Orders", "Other"]);
      expect(responsibilities(appByName(apps as never, "Jobs") as never)).toEqual(["Audit", "Mailer", "Other"]);
    });
  });

  test("a dependency that crosses to another app is dropped", () => {
    const root = project({
      "src/api/main.ts": appImports + `import { Work } from "../worker/work";\n@App({ name: "Api" })\nexport class Main {}\n@Responsibility({ description: "Serves" })\nexport class Serve { constructor(private w: Work) {} }`,
      "src/worker/package.json": '{"name":"worker"}',
      "src/worker/main.ts": appImports + `@App({ name: "Worker" })\nexport class WMain {}`,
      "src/worker/work.ts": appImports + `@Responsibility({ description: "Works" })\nexport class Work {}`,
    });
    const { apps } = toFableApps(analyseAll(root, root, true));
    expect(apps.map((a) => Array.from(a.Components).map((c) => [c.Name, Array.from(c.Dependencies).length]))).toEqual([
      [["Main", 0], ["Serve", 0]],
      [["WMain", 0], ["Work", 0]],
    ]);
  });
});

describe("the monorepo example: one package, several apps (ADR027)", () => {
  // examples/monorepo/typescript is one package (one package.json) with three @App classes. Every decorator names its app.
  const root = resolve(import.meta.dir, "../../../examples/monorepo/typescript");
  const { apps, diagnostics } = toFableApps(analyseAll(root, root, true));
  const app = (name: string) => apps.find((a) => unwrapOption(a.Info!).Name === name)!;
  const names = (xs: Iterable<{ ComponentName: string }>) => Array.from(xs).map((x) => x.ComponentName);

  test("three apps, nothing left out", () => {
    expect(diagnostics).toEqual([]);
    expect(apps.map((a) => unwrapOption(a.Info!).Name)).toEqual(["AdminPortal", "OrderWorker", "StorefrontApi"]);
  });

  test("each class is in the app its decorator names, or the app that reaches it", () => {
    expect(names(app("StorefrontApi").Responsibilities)).toEqual(["AuditLog", "BasketController", "CheckoutService", "PricingRules"]);
    expect(names(app("OrderWorker").Responsibilities)).toEqual(["ShipmentBooker"]);
    expect(names(app("AdminPortal").Responsibilities)).toEqual(["RefundsPage", "AuditLog"]);
    // a class that names two apps is a component of both
    const components = (name: string) => Array.from(app(name).Components).map((c) => c.Name);
    expect(components("StorefrontApi")).toContain("AuditLog");
    expect(components("AdminPortal")).toContain("AuditLog");
    expect(components("OrderWorker")).not.toContain("AuditLog");
  });

  test("users of each kind attach to the app they name", () => {
    const users = (name: string) => Array.from(app(name).Collaborators).filter((c) => c.User).map((c) => [c.Name, c.ComponentName]);
    expect(users("StorefrontApi")).toEqual([["Shopper App", "BasketController"], ["Customer", ""]]);
    expect(users("AdminPortal")).toEqual([["Support Agent", ""]]);
    expect(users("OrderWorker")).toEqual([]);
  });
});

// ADR030: `interaction` on a collaborator
describe("interaction", () => {
  const withInteraction = `import { App, Collaborator, Direction, Interaction, User, defineCollaborator } from "@haya/annotations";\n`;

  test("Publishes implies Downstream and Consumes Upstream; unset is Unspecified", () => {
    const root = project({
      "src/a.ts":
        withInteraction +
        `@Collaborator({ name: "Bus", interaction: Interaction.Publishes })
export class A {}
@Collaborator({ name: "Bus", interaction: Interaction.Consumes })
export class B {}
@Collaborator({ name: "Bus", interaction: Interaction.Consumes, direction: Direction.Upstream })
export class C {}
@Collaborator({ name: "Bus" })
export class D {}`,
    });
    const cs = analyse(root, root).filter((d): d is CollaboratorInfo => d.kind === "collaborator");
    expect(cs.map((c) => [c.componentName, c.interaction, c.direction])).toEqual([
      ["A", "Publishes", "Downstream"],
      ["B", "Consumes", "Upstream"],
      ["C", "Consumes", "Upstream"],
      ["D", "Unspecified", "Downstream"],
    ]);
  });

  test("a direction that contradicts the interaction is an error at the decorator", () => {
    const root = project({
      "src/a.ts":
        withInteraction +
        `@Collaborator({ name: "Bus", interaction: Interaction.Publishes, direction: Direction.Upstream })
export class A {}
@Collaborator({ name: "Bus", interaction: Interaction.Consumes, direction: Direction.Downstream })
export class B {}`,
    });
    const problems = problemsOf(root);
    expect(problems).toHaveLength(2);
    expect(problems[0]).toMatch(/^src\/a\.ts:2:\d+ The collaborator 'Bus' on A publishes, which is always downstream, but its Direction is upstream/);
    expect(problems[1]).toMatch(/^src\/a\.ts:4:\d+ The collaborator 'Bus' on B consumes, which is always upstream, but its Direction is downstream/);
  });

  test("a @User may not publish or consume", () => {
    const root = project({ "src/a.ts": `import { Interaction, User } from "@haya/annotations";\n@User("Pager", { interaction: Interaction.Consumes })\nexport class A {}` });
    expect(problemsOf(root)[0]).toMatch(/The user 'Pager' on A consumes; a user only calls the app, remove interaction/);
  });

  test("a custom collaborator can bake the interaction in", () => {
    const root = project({
      "src/a.ts":
        withInteraction +
        `export const ConsumesOrders = defineCollaborator({ name: "Order Events", interaction: Interaction.Consumes });
@ConsumesOrders({ dataDescription: "OrderPlaced" })
export class Handler {}`,
    });
    const c = analyse(root, root)[0] as CollaboratorInfo;
    expect([c.interaction, c.direction]).toEqual(["Consumes", "Upstream"]);
  });

  test("the interaction reaches the model: a broker that is only a collaborator links a publisher and a consumer", () => {
    const root = project({
      "src/a.ts":
        withInteraction +
        `@App({ name: "Pub", system: "Shop" })
export class PubApp {}
@Collaborator({ name: "Order Events", system: "Shop", interaction: Interaction.Publishes })
export class Announcer {}`,
      "src/sub/package.json": '{"name":"sub","type":"module"}',
      "src/sub/b.ts":
        withInteraction +
        `@App({ name: "Sub", system: "Shop" })
export class SubApp {}
@Collaborator({ name: "Order Events", system: "Shop", interaction: Interaction.Consumes })
export class Handler {}`,
    });
    const { apps, diagnostics } = toFableApps(analyseAll(root, root, false));
    expect(diagnostics.filter((d) => d.isError)).toEqual([]);
    const byName = (n: string) => apps.find((a) => unwrapOption(a.Info!).Name === n)!;
    expect(Array.from(byName("Pub").Collaborators).map((c) => [c.Interaction, c.Direction])).toEqual([[1, 2]]);
    expect(Array.from(byName("Sub").Collaborators).map((c) => [c.Interaction, c.Direction])).toEqual([[2, 1]]);
  });
});

describe("repository settings (ADR037)", () => {
  const imports = `import { App, Responsibility } from "@haya/annotations";\n`;
  const repositories = (root: string, settings?: RepositorySettings) =>
    (settings === undefined ? toFableApps(analyseAll(root, root, false)) : toFableApps(analyseAll(root, root, false), { repository: settings, systems: emptyList() })).apps.map((a) =>
      a.Info === undefined ? "" : unwrapOption(a.Info).Repository,
    );
  const root = () =>
    project({
      "src/main.ts": imports + `@App({ name: "Shop", repository: "org/shop" })\nexport class Main {}\n@Responsibility({ description: "Sells" })\nexport class Sales {}`,
    });

  test("without settings a slug stays as written", () => {
    expect(repositories(root())).toEqual(["org/shop"]);
  });

  test("a base URL expands a slug", () => {
    expect(repositories(root(), new RepositorySettings("https://ghe.example.com/", ""))).toEqual(["https://ghe.example.com/org/shop"]);
  });
});

describe("system descriptions (ADR041)", () => {
  const imports = `import { App, System, system } from "@haya/annotations";\n`;
  const systemsOf = (root: string) =>
    Array.from(toFableApps(analyseAll(root, root, false)).apps[0]!.Systems).map((x) => [x.Name, x.Description, x.Owner, x.Repository]);

  test("@System on a class and a top-level system() call are read, and the class is not a component", () => {
    const root = project({
      "src/main.ts":
        imports +
        `@System({ name: "Shop", description: "The web shop", owner: "Shop Team", repository: "org/shop" })\n@App({ name: "Web", system: "Shop" })\nexport class Main {}\n` +
        `system({ name: "Other", description: "Another one" });\n`,
    });
    const ds = analyse(root, root);
    expect(ds.filter((d) => d.kind === "system")).toMatchObject([
      { name: "Shop", description: "The web shop", owner: "Shop Team", repository: "org/shop" },
      { name: "Other", description: "Another one", owner: "", repository: "" },
    ]);
    expect(ds.filter((d) => d.kind === "app")).toHaveLength(1);
  });

  test("a described system is on the analysis, and an app with no repository takes its system's", () => {
    const root = project({
      "src/main.ts": imports + `@System({ name: "Shop", description: "The web shop", repository: "org/shop" })\n@App({ name: "Web", system: "Shop" })\nexport class Main {}\n`,
    });
    expect(systemsOf(root)).toEqual([["Shop", "The web shop", "", "org/shop"]]);
    const { apps } = toFableApps(analyseAll(root, root, false));
    expect(unwrapOption(apps[0]!.Info!).Repository).toBe("org/shop");
  });

  test("a system without a name is an error", () => {
    const root = project({ "src/main.ts": imports + `@System({ description: "x" })\n@App({ name: "Web" })\nexport class Main {}\n` });
    expect(() => analyse(root, root)).toThrow();
  });
});
