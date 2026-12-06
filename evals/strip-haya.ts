// Removes every Haya annotation from C# sources, so an arm can measure what an agent finds with no Haya at all.
// Library: `stripHayaSource(text)`, `stripHayaDir(dir)`. CLI: `bun evals/strip-haya.ts <dir>` (in place).
import { readdirSync, readFileSync, statSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const HAYA_ATTR = /^\s*(?:[A-Za-z_]+\s*:\s*)?(?:Haya\s*\.\s*)?(?:App|Meta|Responsibility|Collaborator)(?:Attribute)?\s*(?:\(|$)/s;
const USING_HAYA = /^[ \t]*using[ \t]+Haya[ \t]*;[ \t]*\r?\n?/gm;

/** If a string, char literal or comment starts at i, return the index just past it, else -1. */
function skipLiteral(s: string, i: number): number {
  const c = s[i];
  if (c === "/" && s[i + 1] === "/") { const e = s.indexOf("\n", i); return e < 0 ? s.length : e; }
  if (c === "/" && s[i + 1] === "*") { const e = s.indexOf("*/", i + 2); return e < 0 ? s.length : e + 2; }
  if (c === "'") {
    let j = i + 1;
    while (j < s.length && s[j] !== "'" && s[j] !== "\n") j += s[j] === "\\" ? 2 : 1;
    return j + 1;
  }
  if (c === '"' || c === "$" || c === "@") {
    let j = i, dollars = 0, verbatim = false;
    while (s[j] === "$" || s[j] === "@") { if (s[j] === "$") dollars++; else verbatim = true; j++; }
    if (s[j] !== '"') return -1;
    let q = 0;
    while (s[j + q] === '"') q++;
    if (q >= 3) { // raw string: ends at the same number of quotes
      const close = '"'.repeat(q);
      const interpolated = dollars > 0;
      let k = j + q;
      while (k < s.length) {
        if (s.startsWith(close, k)) return k + q;
        if (interpolated && s[k] === "{") {
          let run = 0; while (s[k + run] === "{") run++;
          if (run >= dollars) { k = skipBraces(s, k + run - dollars, dollars); continue; }
          k += run; continue;
        }
        k++;
      }
      return s.length;
    }
    let k = j + 1;
    while (k < s.length) {
      const ch = s[k];
      if (ch === '"') { if (verbatim && s[k + 1] === '"') { k += 2; continue; } return k + 1; }
      if (ch === "\\" && !verbatim) { k += 2; continue; }
      if (dollars > 0 && ch === "{") {
        if (s[k + 1] === "{") { k += 2; continue; }
        k = skipBraces(s, k, 1); continue;
      }
      if (ch === "\n" && !verbatim && dollars === 0) return k; // unterminated, bail
      k++;
    }
    return s.length;
  }
  return -1;
}

/** i is at the first of `depth` opening braces of an interpolation hole; return the index past the matching closers. */
function skipBraces(s: string, i: number, depth: number): number {
  let k = i + depth, d = 1;
  while (k < s.length && d > 0) {
    const e = skipLiteral(s, k);
    if (e >= 0) { k = e; continue; }
    if (s[k] === "{") d++;
    else if (s[k] === "}") d--;
    k++;
  }
  return k + (depth - 1);
}

/** i at '['; return index of the matching ']' (or -1), recording top-level comma positions. */
function matchBracket(s: string, i: number, commas: number[]): number {
  let depth = 0;
  for (let k = i; k < s.length; k++) {
    const e = skipLiteral(s, k);
    if (e >= 0) { k = e - 1; continue; }
    const c = s[k];
    if (c === "(" || c === "[" || c === "{") depth++;
    else if (c === ")" || c === "]" || c === "}") { depth--; if (depth === 0) return c === "]" ? k : -1; }
    else if (c === "," && depth === 1) commas.push(k);
  }
  return -1;
}

export function stripHayaSource(text: string): string {
  const out: string[] = [];
  let last = 0; // start of text not yet copied
  let i = 0;
  while (i < text.length) {
    const e = skipLiteral(text, i);
    if (e >= 0) { i = e; continue; }
    if (text[i] !== "[") { i++; continue; }
    const commas: number[] = [];
    const end = matchBracket(text, i, commas);
    if (end < 0) { i++; continue; }
    // split the section into items
    const bounds = [i, ...commas, end];
    const items: string[] = [];
    for (let b = 0; b < bounds.length - 1; b++) items.push(text.slice(bounds[b] + 1, bounds[b + 1]));
    const haya = items.map((it) => HAYA_ATTR.test(it));
    if (!haya.some(Boolean)) { i++; continue; } // not ours; keep scanning inside (nested [ is harmless)
    out.push(text.slice(last, i));
    let rebuilt = "";
    if (!haya.every(Boolean)) {
      // keep the other attributes; a target prefix ("assembly:") belongs to the whole section
      const target = /^\s*([A-Za-z_]+)\s*:/.exec(items[0])?.[1];
      const kept = items.map((it, n) => ({ it, n })).filter((x) => !haya[x.n]).map((x) => x.it.replace(/^\s*[A-Za-z_]+\s*:\s*/, (m) => (x.n === 0 ? m : m)).trim());
      const first = target && !/^\s*[A-Za-z_]+\s*:/.test(kept[0] ?? "") ? `${target}: ` : "";
      rebuilt = `[${first}${kept.join(", ")}]`;
    }
    i = end + 1;
    last = i;
    if (rebuilt) { out.push(rebuilt); continue; }
    // whole section removed: swallow the rest of its line if nothing else is there, and a doubled blank line
    const lineStart = Math.max(out.join("").lastIndexOf("\n") + 1, 0);
    const before = out.join("");
    const lineHead = before.slice(lineStart);
    let j = i;
    while (text[j] === " " || text[j] === "\t") j++;
    if (/^[ \t]*$/.test(lineHead) && (j >= text.length || text[j] === "\n" || text[j] === "\r")) {
      if (text[j] === "\r") j++;
      if (text[j] === "\n") j++;
      out.length = 0; out.push(before.slice(0, lineStart));
      last = j;
      // collapse: blank line before and blank line after -> keep one
      const prevBlank = /(^|\n)[ \t]*\r?\n$/.test(out[0]) || out[0] === "";
      if (prevBlank) { let k = last; while (/^[ \t]*\r?\n/.test(text.slice(k, k + 200).split("\n")[0] + "\n") && /^[ \t]*\r?\n/.test(text.slice(k)) ) { k += text.slice(k).indexOf("\n") + 1; } last = k; }
      i = last;
    } else {
      // inline attribute: drop whitespace after it
      last = j; i = j;
    }
  }
  out.push(text.slice(last));
  return out.join("").replace(USING_HAYA, "");
}

export function stripHayaDir(dir: string): number {
  let changed = 0;
  const walk = (d: string) => {
    for (const name of readdirSync(d)) {
      const p = join(d, name);
      const st = statSync(p);
      if (st.isDirectory()) { if (name !== "bin" && name !== "obj") walk(p); continue; }
      if (!name.endsWith(".cs")) continue;
      const src = readFileSync(p, "utf8");
      const next = stripHayaSource(src);
      if (next !== src) { writeFileSync(p, next); changed++; }
    }
  };
  walk(dir);
  return changed;
}

if (import.meta.main) {
  const dir = process.argv[2];
  if (!dir) { console.error("usage: bun evals/strip-haya.ts <dir>"); process.exit(2); }
  console.log(`stripped ${stripHayaDir(dir)} file(s) in ${dir}`);
}
