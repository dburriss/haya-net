// Code metrics of a class or interface declaration (ADR038): a purely syntactic pass, no type checker.
// The definitions must count exactly what the C# analyser counts; tests/Haya.Core.Tests/metrics-cases.md pins them.
import ts from "typescript";
import * as path from "node:path";

/** Size and complexity of one type; the shape of `CodeMetrics` in Haya.Core/Model.fs. */
export interface CodeMetricsInfo {
  loc: number;
  lloc: number;
  cc: number;
  cogc: number;
  methods: number;
  maxCc: number;
  maxCogC: number;
}

/** A TypeScript file whose types are not measured: `*.test.ts`, `*.spec.ts` (and tsx/mts/cts), or under `__tests__`, `test` or `tests`. */
export const isTestFile = (relativePath: string): boolean => {
  const parts = relativePath.split(path.sep === "\\" ? /[\\/]/ : "/");
  const file = parts[parts.length - 1] ?? "";
  if (/\.(test|spec)\.[cm]?tsx?$/.test(file)) return true;
  return parts.slice(0, -1).some((p) => p === "__tests__" || p === "test" || p === "tests");
};

const isFunctionLike = (n: ts.Node): boolean =>
  ts.isArrowFunction(n) ||
  ts.isFunctionExpression(n) ||
  ts.isFunctionDeclaration(n) ||
  ts.isMethodDeclaration(n) ||
  ts.isGetAccessorDeclaration(n) ||
  ts.isSetAccessorDeclaration(n) ||
  ts.isConstructorDeclaration(n);

const isLogical = (n: ts.Node): n is ts.BinaryExpression =>
  ts.isBinaryExpression(n) &&
  (n.operatorToken.kind === ts.SyntaxKind.AmpersandAmpersandToken || n.operatorToken.kind === ts.SyntaxKind.BarBarToken);

const CC_TOKENS = new Set<ts.SyntaxKind>([
  ts.SyntaxKind.AmpersandAmpersandToken,
  ts.SyntaxKind.BarBarToken,
  ts.SyntaxKind.QuestionQuestionToken,
  ts.SyntaxKind.AmpersandAmpersandEqualsToken,
  ts.SyntaxKind.BarBarEqualsToken,
  ts.SyntaxKind.QuestionQuestionEqualsToken,
]);

/** McCabe: 1 plus each branch point of the member body (lambdas and local functions fold in). */
const cyclomatic = (body: ts.Node): number => {
  let n = 1;
  const walk = (node: ts.Node): void => {
    if (
      ts.isIfStatement(node) ||
      ts.isForStatement(node) ||
      ts.isForOfStatement(node) ||
      ts.isForInStatement(node) ||
      ts.isWhileStatement(node) ||
      ts.isDoStatement(node) ||
      ts.isCaseClause(node) ||
      ts.isCatchClause(node) ||
      ts.isConditionalExpression(node) ||
      (ts.isBinaryExpression(node) && CC_TOKENS.has(node.operatorToken.kind))
    ) {
      n++;
    }
    ts.forEachChild(node, walk);
  };
  walk(body);
  return n;
};

/** SonarSource cognitive complexity of the member body, without the recursion and labelled-jump increments. */
const cognitive = (body: ts.Node): number => {
  const kids = (node: ts.Node, nesting: number, nestedChild?: ts.Node): number => {
    let sum = 0;
    ts.forEachChild(node, (c) => {
      sum += walk(c, c === nestedChild ? nesting + 1 : nesting, false);
    });
    return sum;
  };
  const walk = (node: ts.Node, nesting: number, elseIf: boolean): number => {
    if (ts.isIfStatement(node)) {
      let sum = (elseIf ? 1 : 1 + nesting) + walk(node.expression, nesting, false) + walk(node.thenStatement, nesting + 1, false);
      const e = node.elseStatement;
      if (e) sum += ts.isIfStatement(e) ? walk(e, nesting, true) : 1 + walk(e, nesting + 1, false);
      return sum;
    }
    if (ts.isForStatement(node) || ts.isForOfStatement(node) || ts.isForInStatement(node) || ts.isWhileStatement(node) || ts.isDoStatement(node)) {
      return 1 + nesting + kids(node, nesting, node.statement);
    }
    if (ts.isSwitchStatement(node)) return 1 + nesting + kids(node, nesting, node.caseBlock);
    if (ts.isCatchClause(node)) return 1 + nesting + kids(node, nesting + 1);
    if (ts.isConditionalExpression(node)) {
      return 1 + nesting + walk(node.condition, nesting, false) + walk(node.whenTrue, nesting + 1, false) + walk(node.whenFalse, nesting + 1, false);
    }
    if (isFunctionLike(node)) return kids(node, nesting + 1);
    if (isLogical(node)) {
      // one increment per run of like operators, in source order; a parenthesised operand starts its own run
      const ops: ts.SyntaxKind[] = [];
      let sum = 0;
      const collect = (e: ts.Expression): void => {
        if (isLogical(e)) {
          collect(e.left);
          ops.push(e.operatorToken.kind);
          collect(e.right);
        } else {
          sum += walk(e, nesting, false);
        }
      };
      collect(node);
      return sum + ops.filter((k, i) => i === 0 || k !== ops[i - 1]).length;
    }
    return kids(node, nesting);
  };
  return walk(body, 0, false);
};

/** The members that are measured: methods, constructors and accessors with a block body. */
const measuredMembers = (decl: ts.ClassLikeDeclaration | ts.InterfaceDeclaration): ts.Block[] => {
  if (!ts.isClassLike(decl)) return [];
  const bodies: ts.Block[] = [];
  for (const m of decl.members) {
    if ((ts.isMethodDeclaration(m) || ts.isConstructorDeclaration(m) || ts.isGetAccessorDeclaration(m) || ts.isSetAccessorDeclaration(m)) && m.body) {
      bodies.push(m.body);
    }
  }
  return bodies;
};

/** Lines of the declaration that hold at least one token: the lines every leaf token of the AST spans. */
const logicalLines = (decl: ts.Node, sf: ts.SourceFile): number => {
  const lines = new Set<number>();
  const lineOf = (pos: number): number => sf.getLineAndCharacterOfPosition(pos).line;
  const walk = (n: ts.Node): void => {
    if (n.kind >= ts.SyntaxKind.FirstJSDocNode && n.kind <= ts.SyntaxKind.LastJSDocNode) return;
    const children = n.getChildren(sf);
    if (children.length > 0) {
      children.forEach(walk);
      return;
    }
    const start = n.getStart(sf);
    const end = n.getEnd();
    if (end <= start) return;
    if (n.kind === ts.SyntaxKind.JsxText && (n as ts.JsxText).containsOnlyTriviaWhiteSpaces) return;
    for (let l = lineOf(start); l <= lineOf(end - 1); l++) lines.add(l);
  };
  walk(decl);
  return lines.size;
};

/** The metrics of a class or interface declaration (ADR038). */
export const metricsOf = (decl: ts.ClassDeclaration | ts.InterfaceDeclaration): CodeMetricsInfo => {
  const sf = decl.getSourceFile();
  // getStart without JSDoc: the first token, a decorator included, and not the comments before it
  const start = decl.getStart(sf);
  const loc = sf.getLineAndCharacterOfPosition(decl.end - 1).line - sf.getLineAndCharacterOfPosition(start).line + 1;
  const lloc = logicalLines(decl, sf);
  let cc = 0;
  let cogc = 0;
  let maxCc = 0;
  let maxCogC = 0;
  const bodies = measuredMembers(decl);
  for (const body of bodies) {
    const c = cyclomatic(body);
    const g = cognitive(body);
    cc += c;
    cogc += g;
    maxCc = Math.max(maxCc, c);
    maxCogC = Math.max(maxCogC, g);
  }
  return { loc, lloc, cc, cogc, methods: bodies.length, maxCc, maxCogC };
};
