// Static analyser for TypeScript codebases: the counterpart of `Haya.Roslyn` (see ADR005).
//
// Reads `@Responsibility`, `@Collaborator`, `@User`, `@App` and `app()` (or the deprecated `meta()`) from the source with the TypeScript compiler API.
// User code is never executed. Annotations are resolved by symbol (following import aliases) to a declaration
// inside the `@haya/annotations` package, never by text matching.
import ts from "typescript";
import * as fs from "node:fs";
import * as path from "node:path";
import { isTestFile, metricsOf, type CodeMetricsInfo } from "./metrics.ts";

/** Name of the package that declares the annotations (`src/Haya.TypeScript`). */
export const ANNOTATIONS_PACKAGE = "@haya/annotations";

export type Direction = "Upstream" | "Downstream";
export type Interaction = "Unspecified" | "Publishes" | "Consumes";
export type Relationship = "Owned" | "Shared" | "Internal" | "External";
export type AppKind = "Service" | "WebApp" | "Api" | "Worker" | "Database" | "Queue" | "Person" | "Agent" | "MobileApp";

const DIRECTIONS: readonly Direction[] = ["Upstream", "Downstream"];
const INTERACTIONS: readonly Interaction[] = ["Unspecified", "Publishes", "Consumes"];
const RELATIONSHIPS: readonly Relationship[] = ["Owned", "Shared", "Internal", "External"];
const APP_KINDS: readonly AppKind[] = ["Service", "WebApp", "Api", "Worker", "Database", "Queue", "Person", "Agent", "MobileApp"];

export interface ImportantInfo {
  kind: "important";
  description: string;
  componentName: string;
  componentSource: string;
  /** Normalised tags (ADR029): lowercase, sorted, no duplicates. */
  tags: string[];
  /** The app named by an explicit `app` option (ADR027); "" when not given. */
  app: string;
  /** Names of the responsibilities (the descriptions) this one is linked to (ADR045), as written. */
  responsibilities: string[];
  /** The package the class is in (see `projectOf`): groups descriptors while the apps are worked out, never written out. */
  project: string;
}

export interface ResponsibilityInfo {
  kind: "responsibility";
  description: string;
  componentName: string;
  componentSource: string;
  /** Normalised tags (ADR029). */
  tags: string[];
  /** The app named by an explicit `app` option (ADR027); "" when not given. */
  app: string;
  /** The package the class is in (see `projectOf`): groups descriptors while the apps are worked out, never written out. */
  project: string;
}

export interface CollaboratorInfo {
  kind: "collaborator";
  /** The direction as resolved: the one `interaction` implies, else the one written, else Downstream (a user: Upstream). */
  direction: Direction;
  /** `Publishes` or `Consumes` (ADR030); "Unspecified" for an ordinary call. Never set on a user. */
  interaction: Interaction;
  tech: string;
  protocol: string;
  dataDescription: string;
  description: string;
  name: string;
  system: string;
  relationship: Relationship;
  componentName: string;
  componentSource: string;
  repository: string;
  owner: string;
  /** What the collaborator is; for a user the kind of user ("Person" unless told otherwise). Unset is reported as "Unspecified". (Not `kind`: the discriminator.) */
  appKind: AppKind | "Unspecified";
  /** True for a `@User` (ADR027): upstream, with no system; named by `name` alone. */
  user: boolean;
  /** Normalised tags (ADR029). */
  tags: string[];
  /** The app named by an explicit `app` option (ADR027); "" when not given. */
  app: string;
  /** Names of the responsibilities (the descriptions) this collaborator is for (ADR045), as written. */
  responsibilities: string[];
  /** The package the class is in (see `projectOf`). */
  project: string;
}

export interface AppInfo {
  kind: "app";
  name: string;
  description: string;
  system: string;
  repository: string;
  owner: string;
  tech: string;
  /** Unset is reported as "Unspecified". (Not `kind`: that is the discriminator of the union.) */
  appKind: AppKind | "Unspecified";
  lifecycle: string;
  tier: string;
  /** Normalised tags (ADR029). */
  tags: string[];
  /** The package the `@App` class or the `app()` call is in (see `projectOf`). */
  project: string;
}

/** What is said about a system as a whole (ADR041): `@System({...})` on a class, or a top-level `system({...})` call. */
export interface SystemInfo {
  kind: "system";
  name: string;
  description: string;
  owner: string;
  repository: string;
  /** The package the `@System` class or the `system()` call is in (see `projectOf`). */
  project: string;
}

export type DescriptorInfo = ResponsibilityInfo | ImportantInfo | CollaboratorInfo | AppInfo | SystemInfo;

export interface ParameterInfo {
  name: string;
  type: string;
}

export type MemberKind = "Method" | "Property" | "Field" | "Event";

export interface MemberInfo {
  name: string;
  kind: MemberKind;
  /** The return/property type as the TypeScript checker prints it, e.g. `Promise<boolean>`. */
  type: string;
  /** Methods only: the parameters in order. */
  parameters: ParameterInfo[];
}

/** The public constructors and members of an annotated class (`--detail members`, ADR017). Order is set by Haya.Core. */
export interface ComponentInfo {
  name: string;
  source: string;
  constructors: ParameterInfo[][];
  members: MemberInfo[];
  /** Size and complexity of the class (ADR038); absent unless metrics were asked for, or for a test file. */
  metrics?: CodeMetricsInfo;
}

/** A class or interface declared in the analysed source: a node of the type graph (ADR018). */
export interface TypeNodeInfo {
  /** Unique within one analysis; only joins nodes and edges. */
  key: string;
  name: string;
  source: string;
  /** An interface or abstract class. */
  abstract: boolean;
  /** 1-based line of the declaration in `source`. */
  line: number;
  /** The package the type is in (see `projectOf`): shares the graph out by app for the cache; never written out. */
  project: string;
  /** Size and complexity of the type (ADR038); absent unless metrics were asked for, or for a test file. */
  metrics?: CodeMetricsInfo;
}

/** Code in `from` refers to `to`; `inherits` when `to` is in an `extends` or `implements` clause of `from`. */
export interface TypeEdgeInfo {
  from: string;
  to: string;
  inherits: boolean;
}

/** What a project analysed with members holds. */
export interface Analysis {
  descriptors: DescriptorInfo[];
  components: ComponentInfo[];
  /** The type graph the dependencies between annotated classes are walked over in Haya.Core (ADR018). Empty without members. */
  typeGraph: { nodes: TypeNodeInfo[]; edges: TypeEdgeInfo[] };
  /** Every annotated class (a class with only `@App` is one), with the package it is in; with or without members. */
  annotated: { name: string; source: string; project: string }[];
  /** The classes that carry `@App`, by the app they declare (ADR027). */
  appClasses: { app: string; name: string; source: string; project: string }[];
}

export interface Problem {
  /** Path relative to the current directory, or undefined when not tied to a source file. */
  file?: string;
  line?: number;
  column?: number;
  message: string;
}

export const formatProblem = (p: Problem): string =>
  p.file === undefined ? p.message : `${p.file}:${p.line ?? 1}:${p.column ?? 1} - ${p.message}`;

/** Thrown when the input cannot be analysed. Carries every problem found, each with file and line where known. */
export class AnalysisError extends Error {
  constructor(readonly problems: Problem[]) {
    super(problems.map(formatProblem).join("\n"));
    this.name = "AnalysisError";
  }
}

type OptionSpec = Record<string, { type: "string" | "string[]" | "Direction" | "Interaction" | "Relationship" | "AppKind" }>;

const RESPONSIBILITY_OPTIONS: OptionSpec = { description: { type: "string" }, tags: { type: "string[]" }, app: { type: "string" } };
const IMPORTANT_OPTIONS: OptionSpec = { description: { type: "string" }, tags: { type: "string[]" }, app: { type: "string" }, responsibilities: { type: "string[]" } };
const COLLABORATOR_OPTIONS: OptionSpec = {
  direction: { type: "Direction" },
  interaction: { type: "Interaction" },
  technology: { type: "string" },
  protocol: { type: "string" },
  dataDescription: { type: "string" },
  description: { type: "string" },
  name: { type: "string" },
  system: { type: "string" },
  relationship: { type: "Relationship" },
  repository: { type: "string" },
  owner: { type: "string" },
  kind: { type: "AppKind" },
  tags: { type: "string[]" },
  app: { type: "string" },
  responsibilities: { type: "string[]" },
};
/**
 * `@User`: the options of a collaborator that apply to a user. A user is always upstream and has no system. `interaction` is
 * read only to be rejected with a clear message (a user only calls the app); it is not in `UserOptions`.
 */
const USER_OPTIONS: OptionSpec = {
  interaction: { type: "Interaction" },
  technology: { type: "string" },
  protocol: { type: "string" },
  dataDescription: { type: "string" },
  description: { type: "string" },
  name: { type: "string" },
  relationship: { type: "Relationship" },
  repository: { type: "string" },
  owner: { type: "string" },
  kind: { type: "AppKind" },
  tags: { type: "string[]" },
  app: { type: "string" },
  responsibilities: { type: "string[]" },
};
const APP_OPTIONS: OptionSpec = {
  name: { type: "string" },
  owner: { type: "string" },
  description: { type: "string" },
  system: { type: "string" },
  repository: { type: "string" },
  technology: { type: "string" },
  kind: { type: "AppKind" },
  lifecycle: { type: "string" },
  tier: { type: "string" },
  tags: { type: "string[]" },
};
const SYSTEM_OPTIONS: OptionSpec = {
  name: { type: "string" },
  description: { type: "string" },
  owner: { type: "string" },
  repository: { type: "string" },
};
/** The deprecated `meta()`: the options of `app()`, with `appName` for `name`. */
const META_OPTIONS: OptionSpec = { ...Object.fromEntries(Object.entries(APP_OPTIONS).filter(([k]) => k !== "name")), appName: { type: "string" } };

/** `App` is the decorator on a class, `app` the top-level call (and `meta` its deprecated form). */
type AnnotationName = "Responsibility" | "Important" | "Collaborator" | "User" | "App" | "app" | "meta" | "System" | "system";
const SPECS: Record<AnnotationName, OptionSpec> = {
  Responsibility: RESPONSIBILITY_OPTIONS,
  Important: IMPORTANT_OPTIONS,
  Collaborator: COLLABORATOR_OPTIONS,
  User: USER_OPTIONS,
  App: APP_OPTIONS,
  app: APP_OPTIONS,
  meta: META_OPTIONS,
  System: SYSTEM_OPTIONS,
  system: SYSTEM_OPTIONS,
};

/** Tags (ADR029), normalised as `Tags.normalise` in Haya.Core: trimmed, lowercased, empty ones dropped, no duplicates, sorted. */
export const normaliseTags = (json: string | undefined): string[] =>
  [...new Set((json ? (JSON.parse(json) as string[]) : []).map((t) => t.trim().toLowerCase()).filter((t) => t !== ""))].sort();

/** A list of strings kept as written (ADR045: responsibility names), from the JSON text `readTags` stores for an array option. */
export const parseStringList = (json: string | undefined): string[] => (json ? (JSON.parse(json) as string[]) : []);

/** Make a path relative to `cwd` like .NET's `Uri.MakeRelativeUri` (forward slashes, URL-escaped). */
export const makeRelativePath = (cwd: string, target: string): string => {
  const rel = path.relative(cwd, target).split(path.sep).join("/");
  return encodeURI(rel).replace(/#/g, "%23").replace(/\?/g, "%3F");
};

/** Resolve the tsconfig.json for `inputPath`, which is either a tsconfig file or a directory containing one. */
export const findConfig = (inputPath: string): string => {
  if (!fs.existsSync(inputPath)) throw new AnalysisError([{ message: `Not found: ${inputPath}` }]);
  if (fs.statSync(inputPath).isDirectory()) {
    const candidate = path.join(inputPath, "tsconfig.json");
    if (!fs.existsSync(candidate)) throw new AnalysisError([{ message: `No tsconfig.json in ${inputPath}` }]);
    return candidate;
  }
  return inputPath;
};

const packageNameCache = new Map<string, string | undefined>();

/** The name of the nearest package.json at or above `dir`. */
const packageNameOf = (dir: string): string | undefined => {
  if (packageNameCache.has(dir)) return packageNameCache.get(dir);
  let name: string | undefined;
  const candidate = path.join(dir, "package.json");
  if (fs.existsSync(candidate)) {
    try {
      name = JSON.parse(fs.readFileSync(candidate, "utf8")).name;
    } catch {
      name = undefined;
    }
  }
  if (name === undefined && path.dirname(dir) !== dir) name = packageNameOf(path.dirname(dir));
  packageNameCache.set(dir, name);
  return name;
};

const packageDirCache = new Map<string, string | undefined>();

/** The nearest folder at or above `dir` that holds `file`, or undefined. */
const nearestDirWith = (dir: string, file: string): string | undefined => {
  const key = `${file}\u0000${dir}`;
  if (packageDirCache.has(key)) return packageDirCache.get(key);
  const found = fs.existsSync(path.join(dir, file)) ? dir : path.dirname(dir) === dir ? undefined : nearestDirWith(path.dirname(dir), file);
  packageDirCache.set(key, found);
  return found;
};

/**
 * The project a source file is in, as the folder of its package relative to `cwd` (`.` for the current folder): the nearest
 * folder with a `package.json`, else the nearest with a `tsconfig.json`, else `fallback`. This is what a class's app is
 * decided by (ADR027): the counterpart of the C# project.
 */
export const projectOf = (fileName: string, cwd: string, fallback: string): string => {
  let real = fileName;
  try { real = fs.realpathSync(fileName); } catch { /* an in-memory or missing file keeps its name */ }
  const dir = path.dirname(real);
  const found = nearestDirWith(dir, "package.json") ?? nearestDirWith(dir, "tsconfig.json") ?? fallback;
  const relative = path.relative(fs.realpathSync(cwd), found).split(path.sep).join("/");
  return relative === "" ? "." : relative;
};

const isHayaDeclaration = (decl: ts.Declaration): boolean =>
  packageNameOf(path.dirname(decl.getSourceFile().fileName)) === ANNOTATIONS_PACKAGE;

/** Analyse the TypeScript project at `inputPath` and return descriptors in the same order as `Haya.Roslyn`. */
export const analyse = (inputPath: string, cwd: string): DescriptorInfo[] => analyseProject(inputPath, cwd, false).descriptors;

/** Analyse the project and also collect each annotated class's public constructors and members (`--detail members`). */
export const analyseWithMembers = (inputPath: string, cwd: string): Analysis => analyseProject(inputPath, cwd, true);

/** The whole analysis, with members only when asked for: what the apps of the project are worked out from (ADR027). */
export const analyseAll = (inputPath: string, cwd: string, withMembers: boolean, withMetrics = false): Analysis =>
  analyseProject(inputPath, cwd, withMembers, withMetrics);

/** Names the C# side leaves out as overrides of `System.Object`; their TypeScript counterparts. */
const OBJECT_MEMBERS = new Set(["toString", "valueOf"]);

type TypeDecl = ts.ClassDeclaration | ts.InterfaceDeclaration;
const isTypeDecl = (n: ts.Node): n is TypeDecl => ts.isClassDeclaration(n) || ts.isInterfaceDeclaration(n);

const analyseProject = (inputPath: string, cwd: string, withMembers: boolean, withMetrics = false): Analysis => {
  const configPath = path.resolve(cwd, findConfig(path.resolve(cwd, inputPath)));
  const read = ts.readConfigFile(configPath, ts.sys.readFile);
  const configProblems = (diags: readonly ts.Diagnostic[]): Problem[] =>
    diags.map((d) => ({ file: path.basename(configPath), message: ts.flattenDiagnosticMessageText(d.messageText, "\n") }));
  if (read.error) throw new AnalysisError(configProblems([read.error]));
  const parsed = ts.parseJsonConfigFileContent(read.config, ts.sys, path.dirname(configPath), undefined, configPath);
  const fatal = parsed.errors.filter((d) => d.category === ts.DiagnosticCategory.Error && d.code !== 18003);
  if (fatal.length > 0) throw new AnalysisError(configProblems(fatal));

  // Project references normally resolve to the referenced project's .d.ts output, which hides its annotations.
  // Analyse the sources of every referenced project (transitively) as part of this program instead.
  const rootNames = new Set(parsed.fileNames);
  const seenConfigs = new Set([configPath]);
  const addReferences = (refs: readonly ts.ProjectReference[] | undefined): void => {
    for (const ref of refs ?? []) {
      const refConfig = ts.resolveProjectReferencePath(ref);
      if (seenConfigs.has(refConfig)) continue;
      seenConfigs.add(refConfig);
      const refRead = ts.readConfigFile(refConfig, ts.sys.readFile);
      if (refRead.error) throw new AnalysisError(configProblems([refRead.error]));
      const refParsed = ts.parseJsonConfigFileContent(refRead.config, ts.sys, path.dirname(refConfig), undefined, refConfig);
      refParsed.fileNames.forEach((f) => rootNames.add(f));
      addReferences(refParsed.projectReferences);
    }
  };
  addReferences(parsed.projectReferences);

  // the folder of the analysed tsconfig: the project of a file with no package.json or tsconfig.json above it
  const rootDir = path.dirname(configPath);
  const program = ts.createProgram({ rootNames: [...rootNames], options: parsed.options });
  const checker = program.getTypeChecker();
  const problems: Problem[] = [];

  const problemAt = (node: ts.Node, message: string): void => {
    const sf = node.getSourceFile();
    const { line, character } = sf.getLineAndCharacterOfPosition(node.getStart(sf));
    problems.push({ file: path.relative(cwd, sf.fileName).split(path.sep).join("/"), line: line + 1, column: character + 1, message });
  };

  /** The symbol an identifier refers to, following import aliases. */
  const resolveSymbol = (node: ts.Node): ts.Symbol | undefined => {
    let sym = checker.getSymbolAtLocation(node);
    if (sym && sym.flags & ts.SymbolFlags.Alias) sym = checker.getAliasedSymbol(sym);
    return sym;
  };

  const calleeName = (callee: ts.Expression): ts.Identifier | undefined =>
    ts.isIdentifier(callee) ? callee : ts.isPropertyAccessExpression(callee) && ts.isIdentifier(callee.name) ? callee.name : undefined;

  const DEFINERS: Record<string, AnnotationName> = {
    defineResponsibility: "Responsibility",
    defineImportant: "Important",
    defineCollaborator: "Collaborator",
    defineUser: "User",
    defineApp: "app",
    defineMeta: "meta",
  };

  /** Defaults of a custom annotation, read once per `define*` call so a problem in them is reported once. */
  const defaultsCache = new Map<ts.CallExpression, Record<string, string>>();

  /**
   * Which Haya annotation a call's callee refers to, if any, with the defaults it carries. The callee is either an
   * annotation from the Haya package, or a custom annotation: a `const` initialised with `defineX({...})`.
   */
  const annotationOf = (callee: ts.Expression): { name: AnnotationName; defaults: Record<string, string>; custom: boolean } | undefined => {
    const nameNode = calleeName(callee);
    if (!nameNode) return undefined;
    const sym = resolveSymbol(nameNode);
    const decls = sym?.declarations ?? [];
    if (!sym) return undefined;
    if (decls.some(isHayaDeclaration)) {
      return sym.name === "Responsibility" || sym.name === "Important" || sym.name === "Collaborator" || sym.name === "User" || sym.name === "App" || sym.name === "app" || sym.name === "meta" || sym.name === "System" || sym.name === "system"
        ? { name: sym.name, defaults: {}, custom: false }
        : undefined;
    }
    const decl = decls.find(ts.isVariableDeclaration);
    const init = decl?.initializer;
    if (!decl || !init || !ts.isCallExpression(init) || !(decl.parent.flags & ts.NodeFlags.Const)) return undefined;
    const definerName = calleeName(init.expression);
    const definer = definerName ? resolveSymbol(definerName) : undefined;
    const name = definer && (definer.declarations ?? []).some(isHayaDeclaration) ? DEFINERS[definer.name] : undefined;
    if (name === undefined) return undefined;
    let defaults = defaultsCache.get(init);
    if (!defaults) {
      defaults = readOptions(init, name, `${definer!.name}()`);
      defaultsCache.set(init, defaults);
    }
    return { name, defaults, custom: true };
  };

  const readEnum = (expr: ts.Expression, enumName: string, allowed: readonly string[], option: string): string | undefined => {
    const sym = ts.isPropertyAccessExpression(expr) ? resolveSymbol(expr.name) : undefined;
    const decl = sym?.valueDeclaration;
    if (
      sym && decl && ts.isEnumMember(decl) && isHayaDeclaration(decl) &&
      ts.isEnumDeclaration(decl.parent) && decl.parent.name.text === enumName && allowed.includes(sym.name)
    ) {
      return sym.name;
    }
    problemAt(expr, `'${option}' must be a ${enumName} member such as ${enumName}.${allowed[0]}; computed values are not supported`);
    return undefined;
  };

  const readString = (expr: ts.Expression, option: string): string | undefined => {
    if (ts.isStringLiteral(expr) || ts.isNoSubstitutionTemplateLiteral(expr)) return expr.text;
    problemAt(expr, `'${option}' must be a string literal or a template literal without substitutions; non-static values are not supported`);
    return undefined;
  };

  /** A `tags` option: an array literal of static strings. Stored as JSON text, since the options are a record of strings. */
  const readTags = (expr: ts.Expression, option: string): string | undefined => {
    if (!ts.isArrayLiteralExpression(expr)) {
      problemAt(expr, `'${option}' must be an array literal of strings such as ["pci"]; non-static values are not supported`);
      return undefined;
    }
    const tags: string[] = [];
    for (const el of expr.elements) {
      const t = ts.isStringLiteral(el) || ts.isNoSubstitutionTemplateLiteral(el) ? el.text : undefined;
      if (t === undefined) problemAt(el, `'${option}' entries must be string literals; non-static values are not supported`);
      else tags.push(t);
    }
    return JSON.stringify(tags);
  };

  /** Read the options object of an annotation call statically. Unset options are absent from the result. */
  const readOptions = (call: ts.CallExpression, name: AnnotationName, label: string, allowMissing = false, argIndex = 0): Record<string, string> => {
    const spec = SPECS[name];
    const result: Record<string, string> = {};
    const arg = call.arguments[argIndex];
    if (!arg) {
      if (!allowMissing) problemAt(call, `${label} requires an options object`);
      return result;
    }
    if (!ts.isObjectLiteralExpression(arg)) {
      problemAt(arg, `${label} options must be an object literal; non-static values are not supported`);
      return result;
    }
    for (const prop of arg.properties) {
      if (ts.isSpreadAssignment(prop)) {
        problemAt(prop, `${label} options cannot use spread; non-static values are not supported`);
        continue;
      }
      if (!ts.isPropertyAssignment(prop)) {
        problemAt(prop, `${label} options must be written as 'name: value' with a static value`);
        continue;
      }
      const key = ts.isIdentifier(prop.name) || ts.isStringLiteral(prop.name) ? prop.name.text : undefined;
      if (key === undefined) {
        problemAt(prop.name, `${label} option names cannot be computed`);
        continue;
      }
      const option = spec[key];
      if (!option) {
        problemAt(prop.name, `Unknown option '${key}' for ${label} (expected: ${Object.keys(spec).join(", ")})`);
        continue;
      }
      const value =
        option.type === "string" ? readString(prop.initializer, key)
        : option.type === "string[]" ? readTags(prop.initializer, key)
        : option.type === "Direction" ? readEnum(prop.initializer, "Direction", DIRECTIONS, key)
        : option.type === "Interaction" ? readEnum(prop.initializer, "Interaction", INTERACTIONS, key)
        : option.type === "AppKind" ? readEnum(prop.initializer, "AppKind", APP_KINDS, key)
        : readEnum(prop.initializer, "Relationship", RELATIONSHIPS, key);
      if (value !== undefined) result[key] = value;
    }
    return result;
  };

  const typeText = (t: ts.Type): string => checker.typeToString(t, undefined, ts.TypeFormatFlags.NoTruncation);

  /** Hidden from other code: `private`, `protected` or an ECMAScript `#private` name. */
  const isHidden = (node: ts.Node): boolean => {
    const flags = ts.getCombinedModifierFlags(node as ts.Declaration);
    if (flags & (ts.ModifierFlags.Private | ts.ModifierFlags.Protected)) return true;
    const name = (node as ts.NamedDeclaration).name;
    return name !== undefined && ts.isPrivateIdentifier(name);
  };

  const parametersOf = (params: readonly ts.ParameterDeclaration[]): ParameterInfo[] =>
    params.map((p) => ({
      name: p.name.getText(),
      type: typeText(checker.getTypeAtLocation(p)),
    }));

  /** The declarations that make up the public signatures: the overloads, or the implementation when there are none. */
  const signatures = <T extends ts.FunctionLikeDeclaration>(decls: T[]): T[] => {
    const overloads = decls.filter((d) => d.body === undefined);
    return overloads.length > 0 ? overloads : decls;
  };

  /** The metrics of a type (ADR038), when asked for and the type is not in a test file or in Haya's own annotations package. */
  const measure = (d: TypeDecl): CodeMetricsInfo | undefined =>
    withMetrics && !isTestFile(makeRelativePath(cwd, d.getSourceFile().fileName)) && !isHayaDeclaration(d) ? metricsOf(d) : undefined;

  /** The public constructors and the public members declared on the class (not inherited). */
  const componentOf = (node: ts.ClassDeclaration, name: string, source: string): ComponentInfo => {
    const ctors = signatures(node.members.filter(ts.isConstructorDeclaration)).filter((c) => !isHidden(c));
    const members: MemberInfo[] = [];
    const methods = new Map<string, ts.MethodDeclaration[]>();
    const accessors = new Set<string>();
    for (const m of node.members) {
      if (isHidden(m) || m.name === undefined || ts.isComputedPropertyName(m.name)) continue;
      const memberName = m.name.getText();
      if (OBJECT_MEMBERS.has(memberName)) continue;
      if (ts.isMethodDeclaration(m)) {
        methods.set(memberName, [...(methods.get(memberName) ?? []), m]);
      } else if (ts.isPropertyDeclaration(m)) {
        members.push({ name: memberName, kind: "Property", type: typeText(checker.getTypeAtLocation(m)), parameters: [] });
      } else if ((ts.isGetAccessorDeclaration(m) || ts.isSetAccessorDeclaration(m)) && !accessors.has(memberName)) {
        // one property per name, whether it has a getter, a setter or both
        accessors.add(memberName);
        const sym = checker.getSymbolAtLocation(m.name);
        const type = sym ? checker.getTypeOfSymbolAtLocation(sym, m) : checker.getTypeAtLocation(m);
        members.push({ name: memberName, kind: "Property", type: typeText(type), parameters: [] });
      }
    }
    for (const [memberName, decls] of methods) {
      for (const d of signatures(decls)) {
        const sig = checker.getSignatureFromDeclaration(d);
        const type = sig ? typeText(checker.getReturnTypeOfSignature(sig)) : "";
        members.push({ name: memberName, kind: "Method", type, parameters: parametersOf(d.parameters) });
      }
    }
    // public parameter properties (`constructor(public repo: Repo)`) are properties of the class
    for (const c of node.members.filter(ts.isConstructorDeclaration)) {
      for (const p of c.parameters) {
        if (ts.isParameterPropertyDeclaration(p, c) && !isHidden(p)) {
          members.push({ name: p.name.getText(), kind: "Property", type: typeText(checker.getTypeAtLocation(p)), parameters: [] });
        }
      }
    }
    const metrics = measure(node);
    return { name, source, constructors: ctors.map((c) => parametersOf(c.parameters)), members, ...(metrics ? { metrics } : {}) };
  };

  /**
   * The type graph of the source (ADR018), the counterpart of `Roslyn.typeGraph`: one node per class or interface, and an
   * edge for each type its code refers to: `extends`/`implements` (`inherits`), and every other identifier that resolves
   * to a class or interface, or to a member declared on one (types, generic arguments, `new`, calls, member access).
   * Decorators are left out. A nested type belongs to its enclosing type unless it is annotated. Type aliases are followed
   * to the classes and interfaces they name. Free functions, enums and class expressions are not nodes. Edges to types that are not nodes (lib, node_modules) are dropped
   * by `Dependencies.attach` in Haya.Core.
   */
  const typeGraphOf = (decls: TypeDecl[], annotated: Set<ts.Node>, nodesOnly = false): Analysis["typeGraph"] => {
    const realPaths = new Map<string, string>();
    const realPath = (f: string): string => {
      let r = realPaths.get(f);
      if (r === undefined) {
        try { r = fs.realpathSync(f); } catch { r = f; }
        realPaths.set(f, r);
      }
      return r;
    };
    // merged declarations (interface + interface, class + interface) are one type: keyed by the first of them
    const keyOf = (d: TypeDecl): string => {
      const sym = d.name ? checker.getSymbolAtLocation(d.name) : undefined;
      const first = sym?.declarations?.find(isTypeDecl) ?? d;
      return `${realPath(first.getSourceFile().fileName)}:${first.pos}`;
    };
    const owner = (d: TypeDecl): TypeDecl => {
      if (annotated.has(d)) return d;
      let result = d;
      for (let p: ts.Node | undefined = d.parent; p; p = p.parent) {
        if (isTypeDecl(p)) {
          result = p;
          if (annotated.has(p)) return p;
        }
      }
      return result;
    };
    // the type a symbol belongs to: a class or interface itself, or the one that declares a method, property or accessor
    const MEMBER = ts.SymbolFlags.Method | ts.SymbolFlags.Property | ts.SymbolFlags.GetAccessor | ts.SymbolFlags.SetAccessor;
    const typeOfSymbol = (sym: ts.Symbol): TypeDecl | undefined => {
      for (const decl of sym.declarations ?? []) {
        if (sym.flags & (ts.SymbolFlags.Class | ts.SymbolFlags.Interface) && isTypeDecl(decl)) return decl;
        if (sym.flags & MEMBER) {
          // a parameter property (`constructor(private x: X)`) is declared on the constructor
          const holder = ts.isParameter(decl) && ts.isConstructorDeclaration(decl.parent) ? decl.parent.parent : decl.parent;
          if (holder && isTypeDecl(holder)) return holder;
        }
      }
      return undefined;
    };
    const nodes = new Map<string, TypeNodeInfo>();
    const edges: TypeEdgeInfo[] = [];
    for (const d of decls) {
      const from = owner(d);
      const fromKey = keyOf(from);
      if (from === d && !nodes.has(fromKey)) {
        const metrics = measure(d);
        nodes.set(fromKey, {
          key: fromKey,
          name: d.name?.text ?? "default",
          source: makeRelativePath(cwd, d.getSourceFile().fileName),
          line: d.getSourceFile().getLineAndCharacterOfPosition((d.name ?? d).getStart()).line + 1,
          abstract: ts.isInterfaceDeclaration(d) || (ts.getCombinedModifierFlags(d) & ts.ModifierFlags.Abstract) !== 0,
          project: projectOf(d.getSourceFile().fileName, cwd, rootDir),
          ...(metrics ? { metrics } : {}),
        });
      }
      // a metrics-only run needs the nodes, not the edges (the expensive part: they use the type checker)
      if (nodesOnly) continue;
      // a local type alias (`type Repo = IRepo | Cache`) stands for the types its definition names: follow it (cycles once)
      const edgeTo = (sym: ts.Symbol | undefined, inherits: boolean, seen: Set<ts.Symbol> = new Set()): void => {
        if (!sym) return;
        const t = typeOfSymbol(sym);
        if (t) {
          edges.push({ from: fromKey, to: keyOf(owner(t)), inherits });
        } else if (sym.flags & ts.SymbolFlags.TypeAlias && !seen.has(sym)) {
          seen.add(sym);
          const named = (n: ts.Node): void => {
            if (ts.isIdentifier(n)) edgeTo(resolveSymbol(n), inherits, seen);
            ts.forEachChild(n, named);
          };
          for (const decl of sym.declarations ?? []) if (ts.isTypeAliasDeclaration(decl)) named(decl.type);
        }
      };
      for (const clause of d.heritageClauses ?? []) {
        for (const t of clause.types) edgeTo(resolveSymbol(ts.isPropertyAccessExpression(t.expression) ? t.expression.name : t.expression), true);
      }
      // the body: not decorators, the heritage clauses (above) or nested types (walked on their own)
      const walk = (n: ts.Node): void => {
        if (ts.isDecorator(n) || ts.isHeritageClause(n) || isTypeDecl(n)) return;
        if (ts.isIdentifier(n)) edgeTo(resolveSymbol(n), false);
        ts.forEachChild(n, walk);
      };
      ts.forEachChild(d, walk);
    }
    return { nodes: [...nodes.values()], edges };
  };

  const components: ComponentInfo[] = [];
  const annotatedClasses: Analysis["annotated"] = [];
  const appClasses: Analysis["appClasses"] = [];
  // every class and interface declared in the source, and the annotated classes among them (ADR018): the dependencies are
  // walked with members, and also when the project has several apps, which place a class that names none by what reaches it
  const typeDecls: TypeDecl[] = [];
  const annotatedDecls = new Set<ts.Node>();
  const responsibilities: ResponsibilityInfo[] = [];
  const importants: ImportantInfo[] = [];
  const collaborators: CollaboratorInfo[] = [];
  const apps: { node: ts.Node; info: AppInfo; call: boolean }[] = [];
  const systems: SystemInfo[] = [];
  const systemInfoOf = (node: ts.Node, o: Record<string, string>, project: string): SystemInfo => {
    if ((o.name ?? "") === "") problemAt(node, "A system needs a name: { name: \"...\" }");
    return { kind: "system", name: o.name ?? "", description: o.description ?? "", owner: o.owner ?? "", repository: o.repository ?? "", project };
  };
  const appInfoOf = (o: Record<string, string>, meta: boolean, project: string): AppInfo => ({
    kind: "app",
    // `meta()` spells the name `appName`
    name: (meta ? o.appName : o.name) ?? "",
    description: o.description ?? "",
    system: o.system ?? "",
    repository: o.repository ?? "",
    owner: o.owner ?? "",
    tech: o.technology ?? "",
    appKind: (o.kind as AppKind | undefined) ?? "Unspecified",
    lifecycle: o.lifecycle ?? "",
    tier: o.tier ?? "",
    tags: normaliseTags(o.tags),
    project,
  });

  const visit = (node: ts.Node, sf: ts.SourceFile): void => {
    if (ts.isClassDeclaration(node)) {
      const componentName = node.name?.text ?? "default";
      const componentSource = makeRelativePath(cwd, sf.fileName);
      const project = projectOf(sf.fileName, cwd, rootDir);
      let annotated = false;
      const appsHere: string[] = [];
      const usersHere: CollaboratorInfo[] = [];
      // ADR027: a user declared on the class that carries `@App` attaches to the app as a whole, so it names no class
      const carriesApp = (ts.getDecorators(node) ?? []).some((d) => {
        const c = ts.isCallExpression(d.expression) ? d.expression : undefined;
        return annotationOf(c ? c.expression : d.expression)?.name === "App";
      });
      for (const decorator of ts.getDecorators(node) ?? []) {
        const call = ts.isCallExpression(decorator.expression) ? decorator.expression : undefined;
        const annotation = annotationOf(call ? call.expression : decorator.expression);
        if (annotation === undefined) continue;
        const { name } = annotation;
        const written = call ? calleeName(call.expression)?.text ?? name : calleeName(decorator.expression)?.text ?? name;
        if (name === "app" || name === "meta" || name === "system") {
          problemAt(decorator, `${annotation.custom ? written : name}() is a function call, not a decorator`);
          continue;
        }
        if (name === "System") {
          // ADR041: says what a system is; it does not make the class a component
          if (!call) {
            problemAt(decorator, `@${written} must be called with an options object`);
            continue;
          }
          systems.push(systemInfoOf(decorator, readOptions(call, name, `@${written}`), project));
          continue;
        }
        if (name === "App") {
          // ADR027: the class is the entry point of an app, and a component of it even when it carries nothing else.
          if (!call) {
            problemAt(decorator, `@${written} must be called with an options object`);
            continue;
          }
          const info = appInfoOf(readOptions(call, name, `@${written}`), false, project);
          apps.push({ node: decorator, info, call: false });
          appsHere.push(info.name);
          appClasses.push({ app: info.name, name: componentName, source: componentSource, project });
          annotated = true;
          continue;
        }
        if (name === "User") {
          if (!call) {
            problemAt(decorator, `@${written} must be called with a name`);
            continue;
          }
          // `@User("Customer", { ... })`; the name may be left out of a custom annotation whose defaults give one: `@X({ ... })`
          const first = call.arguments[0];
          const named = first !== undefined && (ts.isStringLiteral(first) || ts.isNoSubstitutionTemplateLiteral(first));
          if (first !== undefined && !named && !ts.isObjectLiteralExpression(first)) {
            problemAt(first, `@${written} needs the name of the user as a string literal`);
            continue;
          }
          const typed = named ? { name: readString(first, "name") } : {};
          const written_ = readOptions(call, name, `@${written}`, true, named ? 1 : 0);
          const o: Record<string, string | undefined> = { ...annotation.defaults, ...(typed.name !== undefined ? { name: typed.name } : {}), ...written_ };
          annotated = true;
          // `system` and `direction` are not options of `@User`; the name is the one thing it must have
          if ((o.name ?? "") === "") problemAt(decorator, `A user on ${carriesApp ? "an [App] class" : componentName} has no name`);
          if (o.interaction !== undefined && o.interaction !== "Unspecified") {
            problemAt(decorator, `The user '${o.name ?? ""}' on ${carriesApp ? "an [App] class" : componentName} ${o.interaction.toLowerCase()}; a user only calls the app, remove interaction (Publishes and Consumes are for a collaborator)`);
          }
          const user: CollaboratorInfo = {
            kind: "collaborator",
            direction: "Upstream",
            interaction: "Unspecified",
            tech: o.technology ?? "",
            protocol: o.protocol ?? "",
            dataDescription: o.dataDescription ?? "",
            description: o.description ?? "",
            name: o.name ?? "",
            system: "",
            relationship: (o.relationship as Relationship | undefined) ?? "Internal",
            componentName: carriesApp ? "" : componentName,
            componentSource: carriesApp ? "" : componentSource,
            repository: o.repository ?? "",
            owner: o.owner ?? "",
            appKind: (o.kind as AppKind | undefined) ?? "Person",
            user: true,
            tags: normaliseTags(o.tags),
            app: o.app ?? "",
            responsibilities: parseStringList(o.responsibilities),
            project,
          };
          collaborators.push(user);
          if (carriesApp) usersHere.push(user);
          continue;
        }
        if (!call) {
          problemAt(decorator, `@${written} must be called with an options object`);
          continue;
        }
        const o = { ...annotation.defaults, ...readOptions(call, name, `@${written}`, annotation.custom) };
        annotated = true;
        // `Publishes` implies Downstream and `Consumes` Upstream (ADR030); a direction that says otherwise is an error
        const interaction = (o.interaction as Interaction | undefined) ?? "Unspecified";
        const implied: Direction | undefined = interaction === "Publishes" ? "Downstream" : interaction === "Consumes" ? "Upstream" : undefined;
        if (name === "Collaborator" && implied !== undefined && o.direction !== undefined && o.direction !== implied) {
          const word = (d: Direction) => d.toLowerCase();
          problemAt(decorator, `The collaborator '${o.name ?? ""}' on ${componentName} ${interaction.toLowerCase()}, which is always ${word(implied)}, but its Direction is ${word(o.direction as Direction)}; remove direction`);
        }
        if (name === "Responsibility") {
          responsibilities.push({ kind: "responsibility", description: o.description ?? "", componentName, componentSource, tags: normaliseTags(o.tags), app: o.app ?? "", project });
        } else if (name === "Important") {
          importants.push({ kind: "important", description: o.description ?? "", componentName, componentSource, tags: normaliseTags(o.tags), app: o.app ?? "", responsibilities: parseStringList(o.responsibilities), project });
        } else {
          collaborators.push({
            kind: "collaborator",
            direction: implied ?? (o.direction as Direction | undefined) ?? "Downstream",
            interaction,
            tech: o.technology ?? "",
            protocol: o.protocol ?? "",
            dataDescription: o.dataDescription ?? "",
            description: o.description ?? "",
            name: o.name ?? "",
            system: o.system ?? "",
            relationship: (o.relationship as Relationship | undefined) ?? "Internal",
            componentName,
            componentSource,
            repository: o.repository ?? "",
            owner: o.owner ?? "",
            appKind: (o.kind as AppKind | undefined) ?? "Unspecified",
            // a collaborator of kind Person is a user too (ADR027): it says what a collaborator may, and is not held to what `@User` may
            user: o.kind === "Person",
            tags: normaliseTags(o.tags),
            app: o.app ?? "",
            responsibilities: parseStringList(o.responsibilities),
            project,
          });
        }
      }
      // a user on an [App] class belongs to the app that class declares, when it declares one
      if (appsHere.length === 1) for (const u of usersHere) if (u.app === "") u.app = appsHere[0];
      if (annotated) annotatedClasses.push({ name: componentName, source: componentSource, project });
      if (withMembers && annotated) components.push(componentOf(node, componentName, componentSource));
      typeDecls.push(node);
      if (annotated) annotatedDecls.add(node);
    } else if (ts.isInterfaceDeclaration(node)) {
      typeDecls.push(node);
    } else if (ts.isCallExpression(node) && annotationOf(node.expression)?.name === "system") {
      const written = calleeName(node.expression)?.text ?? "system";
      if (!(ts.isExpressionStatement(node.parent) && ts.isSourceFile(node.parent.parent))) {
        problemAt(node, `${written}() must be a top-level statement`);
      } else {
        systems.push(systemInfoOf(node, readOptions(node, "system", `${written}()`), projectOf(node.getSourceFile().fileName, cwd, rootDir)));
      }
    } else if (ts.isCallExpression(node) && (annotationOf(node.expression)?.name === "app" || annotationOf(node.expression)?.name === "meta")) {
      const annotation = annotationOf(node.expression)!;
      const written = calleeName(node.expression)?.text ?? annotation.name;
      if (!(ts.isExpressionStatement(node.parent) && ts.isSourceFile(node.parent.parent))) {
        problemAt(node, `${written}() must be a top-level statement`);
      } else {
        const o = { ...annotation.defaults, ...readOptions(node, annotation.name, `${written}()`, annotation.custom) };
        apps.push({ node, info: appInfoOf(o, annotation.name === "meta", projectOf(node.getSourceFile().fileName, cwd, rootDir)), call: true });
      }
    }
    ts.forEachChild(node, (child) => visit(child, sf));
  };

  const sources = program
    .getSourceFiles()
    .filter(
      (sf) =>
        !sf.isDeclarationFile &&
        // Skip installed packages by path, not by `isSourceFileFromExternalLibrary`: a workspace package linked into
        // node_modules resolves to its real path outside node_modules and must be analysed.
        !program.isSourceFileDefaultLibrary(sf) &&
        !sf.fileName.split("/").includes("node_modules"),
    )
    .sort((a, b) => (a.fileName < b.fileName ? -1 : a.fileName > b.fileName ? 1 : 0));
  // A file can be in the program twice, as a root and again through a symlinked package path: visit it once.
  const visited = new Set<string>();
  for (const sf of sources) {
    const real = fs.realpathSync(sf.fileName);
    if (visited.has(real)) continue;
    visited.add(real);
    visit(sf, sf);
  }

  // the top-level `app()` is the app of its project, so it can be written once per project; `@App` on classes can be
  // written as often as the project has apps (ADR027)
  const called = new Set<string>();
  for (const m of apps.filter((x) => x.call)) {
    if (called.has(m.info.project)) problemAt(m.node, "app() can only be called once per project");
    called.add(m.info.project);
  }
  if (problems.length > 0) throw new AnalysisError(problems);

  const typeGraph =
    withMembers || apps.length > 1 || withMetrics
      ? typeGraphOf(typeDecls, annotatedDecls, !withMembers && apps.length <= 1)
      : { nodes: [], edges: [] };
  return {
    descriptors: [...responsibilities, ...collaborators, ...importants, ...apps.map((m) => m.info), ...systems],
    components,
    typeGraph,
    annotated: annotatedClasses,
    appClasses,
  };
};
