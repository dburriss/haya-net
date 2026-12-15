// Parity check: runs the .NET tool (Haya.Tool) on examples/dotnet and the Bun CLI on examples/typescript/example (and the
// custom attribute examples next to them, and the monorepo example),
// then diffs every output. The source path and the language the tools stamp are the only substitutions.
// Each tool runs from its own example directory, because ComponentSource is relative to the current directory.
//
//   bun run parity            # needs the .NET SDK (the baseline) and `bun install` in examples/typescript/example, examples/typescript/custom-annotations and examples/monorepo/typescript
import { mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";

const repo = resolve(import.meta.dir, "../../..");
const dotnetCwd = join(repo, "examples/dotnet/Example");
const tsCwd = join(repo, "examples/typescript/example");
const hayaTs = join(repo, "src/Haya.Bun/haya.ts");
const dotnetSln = join(repo, "examples/dotnet/Example.sln");
const tool = join(repo, "src/Haya.Tool");
// The built tool is run as a DLL: `dotnet run --no-build` re-resolves the project on every call (about 0.3s of 0.45s).
const netDll = join(tool, "bin/Debug/net10.0/Haya.Tool.dll");
const netCmd = ["dotnet", netDll];
const out = mkdtempSync(join(tmpdir(), "haya-parity-"));

// Each case: output file name and the CLI arguments (without the input path, which goes last for Argu).
const cases: { file: string; args: string[] }[] = [
  { file: "describe.json", args: ["describe", "-o", "describe.json"] },
  { file: "describe.yaml", args: ["describe", "-f", "yaml", "-o", "describe.yaml"] },
  { file: "crc.md", args: ["crc", "-o", "crc.md"] },
  { file: "crc-c.md", args: ["crc", "-c", "-o", "crc-c.md"] },
  { file: "crc-cc.md", args: ["crc", "-cc", "-o", "crc-cc.md"] },
  { file: "diagram.mermaid", args: ["diagram", "-o", "diagram.mermaid"] },
  { file: "diagram-l2.mermaid", args: ["diagram", "--detail", "apps", "-o", "diagram-l2.mermaid"] },
  { file: "diagram-l3.mermaid", args: ["diagram", "--detail", "components", "-o", "diagram-l3.mermaid"] },
  { file: "diagram.html", args: ["diagram", "-f", "html", "-o", "diagram.html"] },
  { file: "diagram-components.html", args: ["diagram", "-f", "html", "--detail", "components", "-o", "diagram-components.html"] },
  { file: "describe-members.json", args: ["describe", "--detail", "members", "-o", "describe-members.json"] },
  { file: "describe-members.yaml", args: ["describe", "-f", "yaml", "--detail", "members", "-o", "describe-members.yaml"] },
  { file: "describe-metrics.json", args: ["describe", "--metrics", "--detail", "members", "-o", "describe-metrics.json"] },
  { file: "diagram-members.html", args: ["diagram", "-f", "html", "--detail", "members", "-o", "diagram-members.html"] },
  { file: "diagram-members.mermaid", args: ["diagram", "--detail", "members", "-o", "diagram-members.mermaid"] },
  { file: "backstage.yaml", args: ["backstage", "-o", "backstage.yaml"] },
  { file: "backstage.json", args: ["backstage", "-f", "json", "-o", "backstage.json"] },
  { file: "datadog.yaml", args: ["datadog", "-o", "datadog.yaml"] },
  { file: "datadog.json", args: ["datadog", "-f", "json", "-o", "datadog.json"] },
  { file: "likec4.c4", args: ["likec4", "-o", "likec4.c4"] },
];

// Never read the developer's own global config: both tools look here instead (and find nothing unless a case writes it).
process.env.HAYA_CONFIG_DIR = join(out, "global-config");

// Timing: every spawned process is attributed to the current section and to its tool (dotnet = the .NET baseline, anything
// else = Bun). The table is printed at the end (also when outputs differ). Server startup in the serve section is not spawnSync,
// so that section shows only its own wall time.
type Bucket = { calls: number; ms: number };
const timing = new Map<string, { wall: number; net: Bucket; bun: Bucket }>();
let currentSection = "setup";
let sectionStart = performance.now();
const bucketOf = (name: string) => {
  let t = timing.get(name);
  if (!t) timing.set(name, (t = { wall: 0, net: { calls: 0, ms: 0 }, bun: { calls: 0, ms: 0 } }));
  return t;
};
const section = (name: string) => {
  const now = performance.now();
  bucketOf(currentSection).wall += now - sectionStart;
  currentSection = name;
  sectionStart = now;
  bucketOf(name);
};
const spawnTimed = (cmd: string[], options: { cwd: string; stdout: "pipe"; stderr: "pipe"; env: Record<string, string | undefined> }) => {
  const t0 = performance.now();
  const p = Bun.spawnSync(cmd, options);
  const b = bucketOf(currentSection)[cmd[0] === "dotnet" ? "net" : "bun"];
  b.calls++;
  b.ms += performance.now() - t0;
  return p;
};
const printTiming = () => {
  section("(end)");
  const f = (ms: number) => (ms / 1000).toFixed(1).padStart(7) + "s";
  const row = (name: string, wall: number, n: Bucket, b: Bucket) =>
    `${name.padEnd(28)}${f(wall)}  ${String(n.calls).padStart(5)} ${f(n.ms)}  ${String(b.calls).padStart(5)} ${f(b.ms)}`;
  console.log(`\n${"section".padEnd(28)}${"wall".padStart(8)}  ${".NET calls / time".padStart(14)}  ${"Bun calls / time".padStart(14)}`);
  let wall = 0; const n: Bucket = { calls: 0, ms: 0 }, b: Bucket = { calls: 0, ms: 0 };
  for (const [name, t] of timing) {
    if (name === "(end)") continue;
    console.log(row(name, t.wall, t.net, t.bun));
    wall += t.wall; n.calls += t.net.calls; n.ms += t.net.ms; b.calls += t.bun.calls; b.ms += t.bun.ms;
  }
  console.log(row("total", wall, n, b));
};

// Independent cases run in a pool (HAYA_PARITY_JOBS at a time, default 6); each collects its output lines, printed in task order.
const jobs = Number(process.env.HAYA_PARITY_JOBS ?? 6);
const pool = async <T>(tasks: (() => Promise<T>)[], n: number): Promise<T[]> => {
  const results: T[] = new Array(tasks.length);
  let next = 0;
  await Promise.all(Array.from({ length: Math.min(n, tasks.length) }, async () => {
    while (next < tasks.length) { const i = next++; results[i] = await tasks[i]!(); }
  }));
  return results;
};
const run = (cmd: string[], cwd: string, env: Record<string, string> = {}) => {
  const p = spawnTimed(cmd, { cwd, stdout: "pipe", stderr: "pipe", env: { ...process.env, ...env } });
  if (p.exitCode !== 0) {
    console.error(`FAILED: ${cmd.join(" ")}\n${p.stdout.toString()}${p.stderr.toString()}`);
    printTiming();
    process.exit(1);
  }
};

const runAsync = async (cmd: string[], cwd: string) => {
  const t0 = performance.now();
  const p = Bun.spawn(cmd, { cwd, stdout: "pipe", stderr: "pipe", env: { ...process.env } });
  const [o, e, code] = await Promise.all([new Response(p.stdout).text(), new Response(p.stderr).text(), p.exited]);
  const b = bucketOf(currentSection)[cmd[0] === "dotnet" ? "net" : "bun"];
  b.calls++;
  b.ms += performance.now() - t0;
  if (code !== 0) {
    console.error(`FAILED: ${cmd.join(" ")}\n${o}${e}`);
    printTiming();
    process.exit(1);
  }
};

section("build .NET tool");
console.log("Building Haya.Tool (.NET baseline)...");
run(["dotnet", "build", tool, "--nologo", "-v", "q"], repo);

// Several describe files at once (same files fed to both tools): merge, cross-links and legacy (0.0) input.
const fixtures = [join(repo, "src/Haya.Bun/scripts/fixtures/ordering.json"), join(repo, "src/Haya.Bun/scripts/fixtures/billing.yaml")];
const multiCases: { file: string; args: string[] }[] = [
  { file: "multi-describe.json", args: ["describe", "-o", "multi-describe.json"] },
  { file: "multi-describe-members.json", args: ["describe", "--detail", "members", "-o", "multi-describe-members.json"] },
  { file: "multi-crc.md", args: ["crc", "-c", "-o", "multi-crc.md"] },
  { file: "multi-crc-cc.md", args: ["crc", "-cc", "-o", "multi-crc-cc.md"] },
  { file: "multi-diagram.mermaid", args: ["diagram", "-o", "multi-diagram.mermaid"] },
  { file: "multi-diagram-l2.mermaid", args: ["diagram", "--detail", "apps", "-o", "multi-diagram-l2.mermaid"] },
  { file: "multi-diagram-l3.mermaid", args: ["diagram", "--detail", "components", "-o", "multi-diagram-l3.mermaid"] },
  { file: "multi-diagram.html", args: ["diagram", "-f", "html", "-o", "multi-diagram.html"] },
  { file: "multi-diagram-components.html", args: ["diagram", "-f", "html", "--detail", "components", "-o", "multi-diagram-components.html"] },
  { file: "multi-backstage.yaml", args: ["backstage", "-o", "multi-backstage.yaml"] },
  { file: "multi-datadog.yaml", args: ["datadog", "-o", "multi-datadog.yaml"] },
  { file: "multi-likec4.c4", args: ["likec4", "-o", "multi-likec4.c4"] },
  { file: "multi-likec4-ordering.c4", args: ["likec4", "--system", "Ordering", "-o", "multi-likec4-ordering.c4"] },
];

// A bigger set: one describe file per system, JSON and YAML mixed (examples/org-explorer).
const orgDir = join(repo, "examples/org-explorer/describe");
const orgFiles = readdirSync(orgDir).sort().map((f) => join(orgDir, f));
const orgCases: { file: string; args: string[] }[] = [
  { file: "org-describe.json", args: ["describe", "-o", "org-describe.json"] },
  { file: "org-crc-cc.md", args: ["crc", "-cc", "-o", "org-crc-cc.md"] },
  { file: "org-diagram.mermaid", args: ["diagram", "-o", "org-diagram.mermaid"] },
  { file: "org-diagram-l2.mermaid", args: ["diagram", "--detail", "apps", "-o", "org-diagram-l2.mermaid"] },
  { file: "org-diagram-l3.mermaid", args: ["diagram", "--detail", "components", "-o", "org-diagram-l3.mermaid"] },
  { file: "org-diagram.html", args: ["diagram", "-f", "html", "-o", "org-diagram.html"] },
  { file: "org-diagram-components.html", args: ["diagram", "-f", "html", "--detail", "components", "-o", "org-diagram-components.html"] },
  { file: "org-describe-members.yaml", args: ["describe", "-f", "yaml", "--detail", "members", "-o", "org-describe-members.yaml"] },
  { file: "org-diagram-members.html", args: ["diagram", "-f", "html", "--detail", "members", "-o", "org-diagram-members.html"] },
  { file: "org-backstage.yaml", args: ["backstage", "-o", "org-backstage.yaml"] },
  { file: "org-datadog.yaml", args: ["datadog", "-o", "org-datadog.yaml"] },
  { file: "org-likec4.c4", args: ["likec4", "-o", "org-likec4.c4"] },
];

let failed = 0;
const total = cases.length * 3 + multiCases.length + orgCases.length;
// (the configuration cases below are counted as they run)
// Code metrics (ADR038) are measured on each language's own source, and the C# and TypeScript twins differ in lines and layout, so their
// numbers are not compared between the two tools: MetricsTests.fs and analyser/metrics.test.ts pin them with the same golden cases
// (tests/Haya.Core.Tests/metrics-cases.md). What is compared is that the same things are measured: `maskMetrics` keeps every `metrics`
// object and its keys and sets each number to 0; `withoutMetrics` (for the explore and site outputs, which print them as rows) drops them.
const mapMetrics = (value: unknown, f: (o: Record<string, unknown>, key: string) => Record<string, unknown> | undefined): unknown => {
  if (Array.isArray(value)) return value.map((v) => mapMetrics(v, f));
  if (value && typeof value === "object") {
    const out: Record<string, unknown> = {};
    for (const [k, v] of Object.entries(value as Record<string, unknown>)) {
      // `unplaced` (the code of shared projects no app reaches, `system ls` and the site's overview) is a metrics object too; so is the `own`
      // of an app's `shared` (ADR039). In a describe file `unplaced` is a list of types, each with its `metrics`, and is walked as any list.
      if ((k === "metrics" || k === "own" || (k === "unplaced" && !Array.isArray(v))) && v && typeof v === "object") {
        const mapped = f(v as Record<string, unknown>, k);
        if (mapped !== undefined) out[k] = mapped;
      } else out[k] = mapMetrics(v, f);
    }
    return out;
  }
  return value;
};
const mapJson = (text: string, f: (o: Record<string, unknown>, key: string) => Record<string, unknown> | undefined) => {
  try {
    return JSON.stringify(mapMetrics(JSON.parse(text), f), null, 2);
  } catch {
    return undefined;
  }
};
const maskMetrics = (text: string) => mapJson(text, (o) => Object.fromEntries(Object.keys(o).map((k) => [k, 0]))) ?? text;
// The C# custom-attributes example keeps its attribute definitions in a project of their own that no app owns (so they are unplaced code,
// carried in `shared`, ADR039); the TypeScript twin is one package, in which they are the app's own types. The two fixtures differ in
// layout there, so that file is compared without `shared`.
const withoutShared = (text: string) => {
  try {
    const doc = JSON.parse(text);
    for (const app of doc.apps ?? []) delete app.shared;
    return JSON.stringify(doc, null, 2);
  } catch {
    return text;
  }
};
const withoutMetrics = (text: string) => {
  // an `unplaced` object stays (empty) so that it is checked to be there on both sides, or on neither
  const asJson = mapJson(text, (_o, key) => (key === "unplaced" ? {} : undefined));
  if (asJson !== undefined) return asJson;
  return text
    // `show` as text and compact: the rows of a class's or an app's metrics
    .replace(/^(?:Code|Complexity|Per method|Density|Metrics)\s{2,}.*\n/gm, "")
    .replace(/^Annotated\s+\d+% of types.*\n/gm, "")
    .replace(/^(?:code|complexity|per method|density|metrics): .*\n/gm, "")
    .replace(/^annotated: \d+% of types.*\n/gm, "")
    // `ls` and `find` rows: the compact segment and the text columns keep their words, the numbers are masked
    .replace(/cog\/100 (?:\d+\.\d|-) worst \d+ types \d+/g, "cog/100 N worst N types N")
    .replace(/cog\/100 (?:\d+\.\d|-)/g, "cog/100 N")
    .replace(/worst \d+(?=\s|$)/gm, "worst N")
    .replace(/annotated (?:\d+%|-)/g, "annotated N")
    // the line `system ls` prints after the rows, and the site's sentence: present on both sides or on neither
    .replace(/unplaced: \d+ types?, \d+ lines of code/g, "unplaced: N types, N lines of code")
    .replace(/Unplaced: \d+ types?, \d+ lines of code/g, "Unplaced: N types, N lines of code")
    // the site's metric cells (`<span class="m" data-sort="N">1.4</span>`)
    .replace(/<span class="m" data-sort="[^"]*">[^<]*<\/span>/g, '<span class="m">N</span>')
    // a graph document embedded in an html page (the explorer): the `metrics` objects stay, empty, so that having them is compared
    .replace(/"metrics": ?\{[^}]*\}/g, '"metrics": {}')
    // the site's pages
    .replace(/<dt>(?:Code|Complexity|Per method|Density|Annotated|Metrics|Types measured|Lines of code|Annotated share)<\/dt><dd>[^<]*<\/dd>/g, "")
    .replace(/<dl class="facts"><\/dl>/g, "");
};
const check = (file: string, net: string, actual: string, say: (line: string) => void = console.log) => {
  const norm = file.includes("describe-metrics") ? (file.startsWith("custom-") ? (t: string) => maskMetrics(withoutShared(t)) : maskMetrics) : file.endsWith(".html") ? withoutMetrics : (t: string) => t;
  const expected = norm(readFileSync(net, "utf8"));
  actual = norm(actual);
  if (file.includes("describe-metrics")) writeFileSync(net, expected);
  if (expected === actual) {
    say(`PASS  ${file}`);
  } else {
    failed++;
    say(`FAIL  ${file}`);
    const mapped = join(out, "bun-mapped-" + file);
    writeFileSync(mapped, actual);
    const d = Bun.spawnSync(["diff", "-u", net, mapped], { stdout: "pipe" });
    say(d.stdout.toString());
  }
};
// The same describe files fed to both tools, so nothing is mapped.
const compareFiles = (list: { file: string; args: string[] }[], files: string[]) => {
  for (const { file, args } of list) {
    const net = join(out, "net-" + file);
    const bun = join(out, "bun-" + file);
    const withOut = (a: string[], o: string) => a.map((x) => (x === file ? o : x));
    run([...netCmd, ...withOut(args, net), ...files], dotnetCwd);
    run(["bun", "run", hayaTs, ...withOut(args, bun), ...files], tsCwd);
    check(file, net, readFileSync(bun, "utf8"));
  }
};
section("multi-describe + org files");
compareFiles(multiCases, fixtures);
compareFiles(orgCases, orgFiles);
// The two tools name different languages by design (the .NET tool stamps `dotnet`, the Bun tool `javascript`), so the
// language of the Bun output is mapped to the .NET one before comparing.
// Datadog calls them `dotnet` and `js` in `spec.languages`.
const sameLanguage = (text: string) =>
  text
    .replaceAll('"language": "javascript"', '"language": "dotnet"')
    .replaceAll("language: javascript", "language: dotnet")
    .replace(/("languages": \[\s*)"js"/g, '$1"dotnet"')
    .replace(/(languages:\n\s+- )js\n/g, "$1dotnet\n")
    // a class's technology comes from its file extension in the component diagram: .ts against .cs
    .replace(/^(\s*Component\([^,]+, "[^"]*", )"TypeScript"/gm, '$1"C#"');
// `--detail members` (ADR017): each compiler prints types in its own short form and each language has its own naming
// convention, so these known differences are mapped from the TypeScript side to the C# one. Only in member and
// parameter `type` values, and in the first letter of a member's name (not a parameter's or class's):
//   Promise<void> -> Task, Promise<T> -> Task<T>, number -> int, boolean -> bool; pay -> Pay
// `<` is written as \u003c in the html page's script-safe JSON.
const csharpType = (t: string) => {
  const escaped = t.includes("\\u003c");
  const mapped = t
    .replaceAll("\\u003c", "<")
    .replace(/Promise<void>/g, "Task")
    .replace(/\bPromise\b/g, "Task")
    .replace(/\bnumber\b/g, "int")
    .replace(/\bboolean\b/g, "bool");
  return escaped ? mapped.replaceAll("<", "\\u003c") : mapped;
};
const sameMembers = (text: string) =>
  text
    // json, compact or indented
    .replace(/("type":\s*")([^"]*)(")/g, (_, a, t, b) => a + csharpType(t) + b)
    .replace(/("kind":\s*"(?:Method|Property|Field|Event)",\s*"name":\s*")(\w)/g, (_, a, c) => a + c.toUpperCase())
    // yaml
    .replace(/^(\s*type: )(.*)$/gm, (_, a, t) => a + csharpType(t))
    .replace(/(kind: (?:Method|Property|Field|Event)\s*\n\s*name: )(\w)/g, (_, a, c) => a + c.toUpperCase());
// The same comparison on a pair of example projects. `tsPath` -> `netPath` (and the `more` pairs, for the files of a second
// app) and the language are the only substitutions.
// The cases only queue up here: they are independent (each has its own output files), so they run in a pool afterwards.
const exampleTasks: (() => Promise<string[]>)[] = [];
const compareExamples = (prefix: string, dotnetDir: string, sln: string, tsDir: string, tsPath: string, netPath: string, more: [string, string][] = []) => {
  for (const { file, args } of cases) {
    exampleTasks.push(async () => {
      const label = prefix + file;
      const net = join(out, "net-" + label);
      const bun = join(out, "bun-" + label);
      const withOut = (a: string[], o: string) => a.map((x) => (x === file ? o : x));
      await Promise.all([runAsync([...netCmd, ...withOut(args, net), sln], dotnetDir), runAsync(["bun", "run", hayaTs, ...withOut(args, bun), "."], tsDir)]);
      const mapped = [[tsPath, netPath], ...more].reduce((text, [from, to]) => text.replaceAll(from, to), readFileSync(bun, "utf8"));
      const lines: string[] = [];
      check(label, net, sameMembers(sameLanguage(mapped)), (l) => lines.push(l));
      return lines;
    });
  }
};
// The example has two apps (ADR027): PaymentsApi in the Example project and the root package, ReceiptWorker in the
// Example.Worker project and in the src/worker package. The worker's files are the second path pair.
section("examples (3, in parallel)");
compareExamples("", dotnetCwd, dotnetSln, tsCwd, "src/ecomm.ts", "HayaEcomm.cs", [["src/worker/worker.ts", "../Example.Worker/Worker.cs"]]);
// One project (one package) hosting three apps, each class naming its app with `App =` (examples/monorepo). The .NET tool runs
// from the Shop project folder, so its component sources are relative to that, like the TypeScript tool's to its package.
compareExamples(
  "monorepo-",
  join(repo, "examples/monorepo/dotnet/Shop"),
  join(repo, "examples/monorepo/dotnet/Monorepo.sln"),
  join(repo, "examples/monorepo/typescript"),
  "src/storefront/basket-controller.ts",
  "Storefront/BasketController.cs",
  [
    ["src/storefront/checkout-service.ts", "Storefront/CheckoutService.cs"],
    ["src/storefront/storefront-api.ts", "Storefront/StorefrontApi.cs"],
    ["src/fulfilment/order-worker.ts", "Fulfilment/OrderWorker.cs"],
    ["src/admin/admin-portal.ts", "Admin/AdminPortal.cs"],
    ["src/admin/refunds-page.ts", "Admin/RefundsPage.cs"],
    ["src/shared/audit-log.ts", "Shared/AuditLog.cs"],
    ["src/shared/legacy-report.ts", "Shared/LegacyReport.cs"],
    ["src/storefront/pricing-rules.ts", "Storefront/PricingRules.cs"],
    ["src/storefront/discount-codes.ts", "Storefront/DiscountCodes.cs"],
  ],
);
// Custom attributes / annotations with defaults (examples/dotnet-custom-attributes, examples/typescript/custom-annotations)
compareExamples(
  "custom-",
  join(repo, "examples/dotnet-custom-attributes"),
  join(repo, "examples/dotnet-custom-attributes/CustomAttributes.sln"),
  join(repo, "examples/typescript/custom-annotations"),
  "src/checkout.ts",
  "Checkout/Checkout.cs",
);
for (const lines of await pool(exampleTasks, jobs)) for (const l of lines) console.log(l);

// Repository settings (ADR037): a base URL and a default repository from the environment expand slugs and fill an app that names none.
// Only the describe output is compared; both tools resolve in Haya.Core when the descriptors are built.
section("repository config");
{
  const env = { HAYA_REPOSITORY__BASEURL: "https://ghe.example.com", HAYA_REPOSITORY__DEFAULT: "org/default" };
  const net = join(out, "net-repository-describe.json");
  const bun = join(out, "bun-repository-describe.json");
  run([...netCmd, "describe", "-o", net, dotnetSln], dotnetCwd, env);
  run(["bun", "run", hayaTs, "describe", "-o", bun, "."], tsCwd, env);
  const resolved = readFileSync(net, "utf8");
  if (!resolved.includes("https://ghe.example.com/org/")) { failed++; console.log("FAIL  repository-describe.json (no slug was expanded)"); }
  else check("repository-describe.json", net, sameMembers(sameLanguage(readFileSync(bun, "utf8").replaceAll("src/ecomm.ts", "HayaEcomm.cs").replaceAll("src/worker/worker.ts", "../Example.Worker/Worker.cs"))));
}

// Systems in the configuration (ADR041): the `systems` section of the global config describes systems that the code says nothing about
// (WebShop and Shipping are only collaborators' systems) and fills what the attributes leave empty (the repository of Ordering). Both
// tools must write the same describe file and the same catalogs.
section("systems config");
{
  const file = join(process.env.HAYA_CONFIG_DIR!, "config.json");
  mkdirSync(process.env.HAYA_CONFIG_DIR!, { recursive: true });
  writeFileSync(
    file,
    JSON.stringify({
      systems: {
        Ordering: { repository: "org/ordering", description: "Ignored: the attribute says it" },
        WebShop: { description: "The storefront of the shop", owner: "Web team" },
        Shipping: { description: "Gets orders to customers", repository: "org/shipping" },
      },
    }),
  );
  const sources = (t: string) => sameMembers(sameLanguage(t.replaceAll("src/ecomm.ts", "HayaEcomm.cs").replaceAll("src/worker/worker.ts", "../Example.Worker/Worker.cs")));
  const outputs: { file: string; args: string[] }[] = [
    { file: "describe.json", args: ["describe", "-o", "describe.json"] },
    { file: "backstage.yaml", args: ["backstage", "-o", "backstage.yaml"] },
    { file: "datadog.yaml", args: ["datadog", "-o", "datadog.yaml"] },
    { file: "likec4.c4", args: ["likec4", "-o", "likec4.c4"] },
    { file: "diagram.mermaid", args: ["diagram", "-o", "diagram.mermaid"] },
  ];
  let described = false;
  for (const { file: name, args } of outputs) {
    const net = join(out, "net-systems-" + name);
    const bun = join(out, "bun-systems-" + name);
    const withOut = (a: string[], o: string) => a.map((x) => (x === name ? o : x));
    run([...netCmd, ...withOut(args, net), dotnetSln], dotnetCwd);
    run(["bun", "run", hayaTs, ...withOut(args, bun), "."], tsCwd);
    if (name === "describe.json") described = readFileSync(net, "utf8").includes("Gets orders to customers") && readFileSync(net, "utf8").includes("https://github.com/org/ordering");
    check("systems-" + name, net, sources(readFileSync(bun, "utf8")));
  }
  if (!described) { failed++; console.log("FAIL  systems-describe.json (the configuration was not applied)"); }
  rmSync(file);
}

// Configuration (ADR020): a local .haya/config.json, a global one and an environment variable, no flags. Both tools run in
// their own directory with the same files and must write the same files with the same content.
const configJson = {
  output: { path: "generated", formats: ["yaml"] },
  crc: { diagram: "apps" },
  diagram: { format: "html", detail: "components" },
  backstage: { format: "json" },
  viewer: { detail: "apps", complexity: { systems: [2, 3, 4, 5], links: [1, 2, 3, 4] } },
};
const configCommands = [["crc"], ["describe"], ["diagram"], ["backstage"], ["datadog"]];
const configRuns: Record<string, string>[] = [{}, { HAYA_VIEWER__DETAIL: "components", HAYA_DIAGRAM__FORMAT: "mermaid" }];
const configResult = (cwd: string, env: Record<string, string>) => {
  mkdirSync(join(cwd, ".haya"), { recursive: true });
  writeFileSync(join(cwd, ".haya/config.json"), JSON.stringify(configJson));
  mkdirSync(process.env.HAYA_CONFIG_DIR!, { recursive: true });
  writeFileSync(join(process.env.HAYA_CONFIG_DIR!, "config.json"), JSON.stringify({ output: { path: "overridden" }, backstage: { output: "generated/catalog.json" } }));
  for (const c of configCommands) {
    run(cwd === join(out, "config-net") ? [...netCmd, ...c, ...orgFiles] : ["bun", "run", hayaTs, ...c, ...orgFiles], cwd, env);
  }
  const dir = join(cwd, "generated");
  return Object.fromEntries(readdirSync(dir).sort().map((f) => [f, readFileSync(join(dir, f), "utf8")]));
};
section("config");
let configTotal = 0;
configRuns.forEach((env, i) => {
  const net = join(out, `config-net`), bun = join(out, `config-bun`);
  for (const d of [net, bun]) { rmSync(d, { recursive: true, force: true }); mkdirSync(d, { recursive: true }); }
  const a = configResult(net, env), b = configResult(bun, env);
  const names = [...new Set([...Object.keys(a), ...Object.keys(b)])].sort();
  for (const n of names) {
    configTotal++;
    const label = `config-${i}-${n}`;
    if (a[n] !== undefined && a[n] === b[n]) console.log(`PASS  ${label}`);
    else { failed++; console.log(`FAIL  ${label} (${a[n] === undefined ? "missing from .NET" : b[n] === undefined ? "missing from Bun" : "content differs"})`); }
  }
});
// The explore commands (ADR023/024): the same questions put to both tools, each with a cache of its own in a scratch directory
// (built on the first question from the solution on the .NET side and the tsconfig.json on the Bun side), comparing the exit
// code and stdout. Only exact-name queries and `ls` are compared: `find <term>` and `ls <term>` retrieve and rank with Ferret on
// .NET and with Query's own score here, so a loose term finds different things; they are compared by exact name only.
const exploreRun = (cmd: string[], cwd: string) => {
  const p = spawnTimed(cmd, { cwd, stdout: "pipe", stderr: "pipe", env: { ...process.env, NO_COLOR: "1" } });
  return { code: p.exitCode, out: p.stdout.toString(), err: p.stderr.toString() };
};
// The same, without blocking, for the pool. The time it adds up is summed process time, so it can exceed the section's wall time.
const exploreRunAsync = async (cmd: string[], cwd: string) => {
  const t0 = performance.now();
  const p = Bun.spawn(cmd, { cwd, stdout: "pipe", stderr: "pipe", env: { ...process.env, NO_COLOR: "1" } });
  const [out, err, code] = await Promise.all([new Response(p.stdout).text(), new Response(p.stderr).text(), p.exited]);
  const b = bucketOf(currentSection)[cmd[0] === "dotnet" ? "net" : "bun"];
  b.calls++;
  b.ms += performance.now() - t0;
  return { code, out, err };
};
// the age in the compact header: both caches were built a moment ago
const sameAge = (text: string) => text.replace(/(haya index · )(?:just now|\d+[mhd] ago)/g, "$1just now");
const exploreExamples: { prefix: string; dotnetDir: string; sln: string; tsDir: string; apps: string[]; systems: string[]; terms: [string, string][]; types: string[]; pairs: [string, string][] }[] = [
  {
    prefix: "dotnet",
    dotnetDir: dotnetCwd,
    sln: dotnetSln,
    tsDir: tsCwd,
    // the broker has no [App]: it is a node only because PaymentsApi publishes to it and ReceiptWorker consumes from it (ADR030)
    apps: ["PaymentsApi", "ReceiptWorker", "Payment Events"],
    systems: ["Ordering"],
    terms: [["PaymentsApi", "app:ordering_payments_api"], ["Ordering", "sys:ordering"]],
    types: ["PaymentService"],
    pairs: [["src/ecomm.ts", "HayaEcomm.cs"], ["src/worker/worker.ts", "../Example.Worker/Worker.cs"]],
  },
  {
    prefix: "monorepo",
    dotnetDir: join(repo, "examples/monorepo/dotnet/Shop"),
    sln: join(repo, "examples/monorepo/dotnet/Monorepo.sln"),
    tsDir: join(repo, "examples/monorepo/typescript"),
    apps: ["StorefrontApi", "OrderWorker", "AdminPortal"],
    systems: ["Shop", "Payments"],
    terms: [["StorefrontApi", "app:shop_storefront_api"], ["Shop", "sys:shop"]],
    types: [],
    pairs: [
      ["src/storefront/basket-controller.ts", "Storefront/BasketController.cs"],
      ["src/storefront/checkout-service.ts", "Storefront/CheckoutService.cs"],
      ["src/storefront/storefront-api.ts", "Storefront/StorefrontApi.cs"],
      ["src/fulfilment/order-worker.ts", "Fulfilment/OrderWorker.cs"],
      ["src/admin/admin-portal.ts", "Admin/AdminPortal.cs"],
      ["src/admin/refunds-page.ts", "Admin/RefundsPage.cs"],
      ["src/shared/audit-log.ts", "Shared/AuditLog.cs"],
      ["src/storefront/pricing-rules.ts", "Storefront/PricingRules.cs"],
      ["src/storefront/discount-codes.ts", "Storefront/DiscountCodes.cs"],
      ["src/shared/legacy-report.ts", "Shared/LegacyReport.cs"],
    ],
  },
];
// compact and json for each question; --through-events only where the verb takes it
const exploreQuestions = (e: (typeof exploreExamples)[number]): string[][] => {
  const qs: string[][] = [["app", "ls"], ["system", "ls"], ["owner", "ls"], ["repo", "ls"], ["repo", "ls", "--system", e.systems[0]!], ["type", "ls", "--app", e.apps[0]!]];
  for (const a of e.apps) {
    qs.push(["app", "show", a], ["app", "uses", a], ["app", "used-by", a], ["app", "uses", a, "--depth", "2"], ["app", "impact", a], ["app", "impact", a, "--through-events"]);
  }
  for (const s of e.systems) qs.push(["system", "show", s], ["system", "uses", s], ["system", "used-by", s], ["system", "uses", s, "--expand"], ["system", "impact", s]);
  for (const t of e.types) qs.push(["type", "show", t], ["type", "uses", t]);
  qs.push(["app", "show", "NoSuchApp"], ["repo", "show", "NoSuchRepo"]);
  return qs;
};
// the C# and TypeScript sources and member naming differ by design (see sameMembers above), and so do source:line locations
// and the namespace C# puts in a type's full name and id (`Example.PaymentService`; two same-named classes of different
// namespaces get a `~2` id, where the TypeScript twin has no namespaces)
let exploreTotal = 0;
const withoutNamespaces = (text: string) =>
  text
    .replace(/Example\.Worker\./g, "")
    .replace(/Example\./g, "")
    .replace(/~\d+/g, "")
    .replace(/^name: .*\n/gm, "")
    .replace(/^\s*"fullName": .*\n/gm, "");
const compareExplore = (label: string, net: ReturnType<typeof exploreRun>, bun: ReturnType<typeof exploreRun>, e: (typeof exploreExamples)[number], orderless = false, say: (line: string) => void = console.log) => {
  const n = ++exploreTotal;
  const norm = (text: string, isBun: boolean) => {
    let t = sameAge(text);
    if (isBun) {
      t = e.pairs.reduce((acc, [from, to]) => acc.replaceAll(from, to), sameMembers(sameLanguage(t)));
    }
    // the metrics go before the line masking below, which leaves json that does not parse
    t = withoutMetrics(t);
    // `path:line` of a type, and the line field of its json
    t = withoutNamespaces(t.replace(/(\.(?:cs|ts)):\d+/g, "$1:N").replace(/("line": )\d+/g, "$1N"));
    return withoutMetrics(t);
  };
  // a sorted `ls` is compared as a set of lines: the twins measure different numbers, so their orders differ by design (the order
  // itself is checked on one shared cache below)
  const lines = (t: string) => (orderless ? t.split("\n").sort().join("\n") : t);
  const a = lines(norm(net.out, false)), b = lines(norm(bun.out, true));
  if (net.code === bun.code && a === b) say(`PASS  ${label}`);
  else {
    failed++;
    say(`FAIL  ${label} (exit ${net.code} vs ${bun.code})`);
    const x = join(out, `net-explore-${n}.txt`), y = join(out, `bun-explore-${n}.txt`);
    writeFileSync(x, a);
    writeFileSync(y, b);
    say(Bun.spawnSync(["diff", "-u", x, y], { stdout: "pipe" }).stdout.toString());
    if (net.err.trim() !== bun.err.trim()) say(`stderr .NET: ${net.err.trim()}\nstderr Bun: ${bun.err.trim()}`);
  }
};
section("explore");
// The questions are independent reads of caches that are already built, so they run in a pool. Each task collects its own output
// lines, which are printed in task order afterwards (the log reads the same on every run). The first question of an example runs
// alone first: it builds both caches, and two first questions racing would both try to build.
for (const e of exploreExamples) {
  const netCache = join(out, `cache-net-${e.prefix}`), bunCache = join(out, `cache-bun-${e.prefix}`);
  const netBase = [...netCmd];
  const tasks: (() => Promise<string[]>)[] = [];
  const both = async (q: string[], format: string[], netCacheDir: string, bunCacheDir: string) =>
    Promise.all([
      exploreRunAsync([...netBase, ...q, ...format, "--cache", netCacheDir, "--input", e.sln], e.dotnetDir),
      exploreRunAsync(["bun", "run", hayaTs, ...q, ...format, "--cache", bunCacheDir], e.tsDir),
    ]);
  const ask = (q: string[], format: string[], note = "", orderless = false) =>
    tasks.push(async () => {
      const lines: string[] = [];
      const [net, bun] = await both(q, format, netCache, bunCache);
      compareExplore(`explore-${e.prefix}: ${q.join(" ")} ${format.join(" ")}${note}`, net, bun, e, orderless, (l) => lines.push(l));
      return lines;
    });
  for (const q of exploreQuestions(e)) for (const format of [["--format", "compact"], ["--json"]]) ask(q, format);
  // `ls --sort`: the same rows (and the same measured things) on both sides, whatever order the numbers give
  for (const noun of ["app", "system"]) for (const key of ["density", "size"]) ask([noun, "ls", "--sort", key], ["--format", "compact"], " (same rows, order not compared)", true);
  // text output (the default on a terminal) too, once per verb
  ask(["app", "show", e.apps[0]!], ["--format", "text"]);
  ask(["app", "impact", e.apps[0]!], ["--format", "text", "--ids"]);
  // `find <term>` and `ls <term>` retrieve with Ferret on .NET, so their hits and order differ: what must hold is that both
  // answer (exit 0) and both find the thing the term names exactly
  for (const [term, id] of e.terms) {
    for (const q of [["find", term], ["app", "ls", term], ["system", "ls", term]]) {
      tasks.push(async () => {
        const lines: string[] = [];
        exploreTotal++;
        const [net, bun] = await both(q, ["--json"], netCache, bunCache);
        const label = `explore-${e.prefix}: ${q.join(" ")} --json (exact name, not compared line by line)`;
        const found = (r: ReturnType<typeof exploreRun>) => r.code === 0 && r.out.includes(`"id": "${id}"`);
        // `app ls Ordering` and `system ls StorefrontApi` rightly find nothing of that id: only the matching noun must
        const expectFound = q[0] === "find" || (q[0] === "app") === id.startsWith("app:");
        if (net.code === bun.code && (!expectFound || (found(net) && found(bun)))) lines.push(`PASS  ${label}`);
        else { failed++; lines.push(`FAIL  ${label}: .NET ${net.code} found=${found(net)}, Bun ${bun.code} found=${found(bun)}\n${bun.err}`); }
        return lines;
      });
    }
  }
  // the ORDER of a sort: each tool sorts the same cache (built by .NET, then built by Bun), so the numbers are the same and the two
  // sorts must agree exactly, ties and rows without metrics included
  const sortKeys = ["name", "density", "density-cc", "worst", "size", "types", "annotated"];
  for (const [owner, cache] of [[".NET", netCache], ["Bun", bunCache]] as const) {
    const cases: string[][] = [];
    for (const noun of ["app", "system"]) for (const key of sortKeys) cases.push([noun, "ls", "--sort", key], [noun, "ls", "--sort", key, "--asc"], [noun, "ls", "--sort", key, "--desc", "--limit", "2"]);
    if (e.apps[0]) for (const key of ["name", "size", "worst"]) cases.push(["type", "ls", "--app", e.apps[0], "--sort", key]);
    for (const q of cases) for (const format of [["--format", "compact"], ["--json"]]) {
      tasks.push(async () => {
        const lines: string[] = [];
        const n = ++exploreTotal;
        const [net, bun] = await both(q, format, cache, cache);
        const label = `explore-${e.prefix}: ${q.join(" ")} ${format.join(" ")} (${owner} cache, same order on both tools)`;
        if (net.code === bun.code && sameAge(net.out) === sameAge(bun.out)) lines.push(`PASS  ${label}`);
        else {
          failed++;
          lines.push(`FAIL  ${label} (exit ${net.code} vs ${bun.code})`);
          writeFileSync(join(out, `net-sort-${n}.txt`), net.out);
          writeFileSync(join(out, `bun-sort-${n}.txt`), bun.out);
          lines.push(Bun.spawnSync(["diff", "-u", join(out, `net-sort-${n}.txt`), join(out, `bun-sort-${n}.txt`)], { stdout: "pipe" }).stdout.toString());
        }
        return lines;
      });
    }
  }
  const [first, ...rest] = tasks;
  for (const l of await first!()) console.log(l);
  for (const lines of await pool(rest, jobs)) for (const l of lines) console.log(l);
  // a cache written by one tool is read by the other: the Bun tool answers from the cache .NET built, and the other way round
  const crossBun = exploreRun(["bun", "run", hayaTs, "app", "ls", "--format", "compact", "--cache", netCache], e.tsDir);
  const crossNet = exploreRun([...netBase, "app", "ls", "--format", "compact", "--cache", bunCache], e.dotnetDir);
  exploreTotal += 2;
  for (const [label, r] of [[`.NET cache read by Bun (${e.prefix})`, crossBun], [`Bun cache read by .NET (${e.prefix})`, crossNet]] as const) {
    const names = (r.out.match(/^app:\S+/gm) ?? []).length;
    if (r.code === 0 && names === e.apps.length && !r.err.includes("Building")) console.log(`PASS  ${label}`);
    else { failed++; console.log(`FAIL  ${label}: exit ${r.code}\n${r.out}${r.err}`); }
  }
}

// `site generate` (ADR033): both tools write a folder; every file of it must match. The describe files are fed to both tools
// unchanged (byte-identical). The example pairs go through the same mapping as the other outputs: the C# and TypeScript
// sources and member naming differ by design, so those are compared after mapping the TypeScript side to the C# one.
const filesUnder = (dir: string, base = dir): string[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
    e.isDirectory() ? filesUnder(join(dir, e.name), base) : [join(dir, e.name).slice(base.length + 1)],
  ).sort();
let siteTotal = 0;
const compareSite = (label: string, netDir: string, bunDir: string, mapBun: (text: string) => string, mapNet: (text: string) => string = (t) => t) => {
  const a = filesUnder(netDir), b = filesUnder(bunDir);
  const names = [...new Set([...a, ...b])].sort();
  for (const n of names) {
    siteTotal++;
    const inNet = a.includes(n), inBun = b.includes(n);
    if (inNet && inBun) {
      const x = mapNet(readFileSync(join(netDir, n), "utf8")), y = mapBun(readFileSync(join(bunDir, n), "utf8"));
      if (x === y) { console.log(`PASS  site ${label}: ${n}`); continue; }
      failed++;
      console.log(`FAIL  site ${label}: ${n} (content differs)`);
      const mapped = join(out, "bun-mapped-site"), netMapped = join(out, "net-mapped-site");
      writeFileSync(netMapped, x);
      writeFileSync(mapped, y);
      console.log(Bun.spawnSync(["diff", "-u", netMapped, mapped], { stdout: "pipe" }).stdout.toString().split("\n").slice(0, 40).join("\n"));
    } else { failed++; console.log(`FAIL  site ${label}: ${n} (missing from ${inNet ? "Bun" : ".NET"})`); }
  }
};
const siteDescribe = (label: string, inputs: string[]) => {
  const net = join(out, `site-net-${label}`), bun = join(out, `site-bun-${label}`);
  run([...netCmd, "site", "generate", "-o", net, "--cache", join(out, `site-cache-net-${label}`), ...inputs.flatMap((i) => ["--input", i])], dotnetCwd);
  run(["bun", "run", hayaTs, "site", "generate", "-o", bun, "--cache", join(out, `site-cache-bun-${label}`), ...inputs.flatMap((i) => ["--input", i])], tsCwd);
  compareSite(label, net, bun, (t) => t);
};
section("site generate");
siteDescribe("multi", fixtures);
siteDescribe("org", orgFiles);
for (const e of exploreExamples) {
  const net = join(out, `site-net-${e.prefix}`), bun = join(out, `site-bun-${e.prefix}`);
  run([...[...netCmd], "site", "generate", "-o", net, "--cache", join(out, `site-cache-net-${e.prefix}`), "--input", e.sln], e.dotnetDir);
  run(["bun", "run", hayaTs, "site", "generate", "-o", bun, "--cache", join(out, `site-cache-bun-${e.prefix}`)], e.tsDir);
  // the C# and TypeScript twins are different files, so a component's line in its source link (`#L124`) differs by design
  const withoutLines = (t: string) => t.replace(/(blob\/HEAD\/[^"#\s]*)#L\d+/g, "$1#L");
  compareSite(e.prefix, net, bun, (t) => withoutMetrics(withoutLines(withoutNamespaces(sameMembers(sameLanguage(e.pairs.reduce((acc, [from, to]) => acc.replaceAll(from, to), t)))))), (t) => withoutMetrics(withoutLines(withoutNamespaces(t))));
}

// `site serve`: both servers answer the same requests over HTTP from the same describe-file fixture (two starts per tool: one
// without and one with --cors). Status, Content-Type, Vary, Allow and the body must match byte for byte. Known accepted
// differences (Date, Server, Content-Length casing on HEAD, no Content-Length on 204, dot-segment paths) are not compared.
let serveTotal = 0;
section("site serve");
{
  const freePort = () => { const s = Bun.serve({ port: 0, fetch: () => new Response("") }); const p = s.port as number; s.stop(true); return p; };
  const start = async (label: string, cmd: string[], cwd: string, port: number) => {
    const proc = Bun.spawn(cmd, { cwd, stdout: "ignore", stderr: "ignore", env: { ...process.env } });
    const deadline = Date.now() + 90_000;
    while (Date.now() < deadline) {
      if (proc.exitCode !== null) throw new Error(`${label} server exited early (${proc.exitCode})`);
      try { await fetch(`http://127.0.0.1:${port}/`); return proc; } catch { await Bun.sleep(300); }
    }
    proc.kill();
    throw new Error(`${label} server did not start`);
  };
  const stopAll = async (procs: { kill: () => void; exited: Promise<number> }[]) => {
    for (const p of procs) p.kill();
    await Promise.all(procs.map((p) => p.exited));
  };
  const seen = (r: Response, names: string[]) => names.map((n) => `${n}: ${r.headers.get(n) ?? "-"}`).join("; ");
  const checks: { label: string; path: string; init?: RequestInit }[] = [
    { label: "/", path: "/" },
    { label: "/ Accept json", path: "/", init: { headers: { Accept: "application/json" } } },
    { label: "/index.json", path: "/index.json" },
    { label: "/?format=json", path: "/?format=json" },
    { label: "app page", path: "/apps/ordering/api" },
    { label: "app page .json", path: "/apps/ordering/api.json" },
    { label: "system page", path: "/systems/ordering" },
    { label: "system page .json", path: "/systems/ordering.json" },
    { label: "owner page", path: "/owners/ordering-team" },
    { label: "owner page .json", path: "/owners/ordering-team.json" },
    { label: "404", path: "/nope" },
    { label: "406 Accept image/png", path: "/", init: { headers: { Accept: "image/png" } } },
    { label: "405 POST", path: "/", init: { method: "POST", body: "x=1" } },
    { label: "/assets/style.css", path: "/assets/style.css" },
    { label: "/assets/search.json", path: "/assets/search.json" },
    { label: "OPTIONS", path: "/", init: { method: "OPTIONS" } },
  ];
  const group = async (cors: boolean) => {
    const tag = cors ? "cors" : "plain";
    const netPort = freePort(), bunPort = freePort();
    const netArgs = ["site", "serve", "--host", "127.0.0.1", "--port", String(netPort), "--cache", join(out, `serve-cache-net-${tag}`), ...fixtures.flatMap((i) => ["--input", i]), ...(cors ? ["--cors"] : [])];
    const bunArgs = ["site", "serve", "--host", "127.0.0.1", "--port", String(bunPort), "--cache", join(out, `serve-cache-bun-${tag}`), ...fixtures.flatMap((i) => ["--input", i]), ...(cors ? ["--cors"] : [])];
    const procs: Awaited<ReturnType<typeof start>>[] = [];
    try {
      procs.push(await start(".NET", ["dotnet", netDll, ...netArgs], out, netPort));
      procs.push(await start("Bun", ["bun", "run", hayaTs, ...bunArgs], out, bunPort));
      // the cors group only checks one 200 and the preflight, the plain group everything (the CORS headers are compared in both)
      for (const c of cors ? [checks[0], checks[checks.length - 1]] : checks) {
        const label = `serve ${tag}: ${c.label}`;
        serveTotal++;
        const [n, b] = await Promise.all([fetch(`http://127.0.0.1:${netPort}${c.path}`, c.init), fetch(`http://127.0.0.1:${bunPort}${c.path}`, c.init)]);
        const names = ["content-type", "vary", "allow", "access-control-allow-origin", "access-control-allow-methods", "access-control-allow-headers", "access-control-max-age"];
        const [nb, bb] = await Promise.all([n.text(), b.text()]);
        if (n.status === b.status && seen(n, names) === seen(b, names) && nb === bb) console.log(`PASS  ${label} (${n.status})`);
        else { failed++; console.log(`FAIL  ${label}: .NET ${n.status} [${seen(n, names)}] ${nb.length} bytes; Bun ${b.status} [${seen(b, names)}] ${bb.length} bytes`); }
      }
    } catch (e) {
      serveTotal++;
      failed++;
      console.log(`FAIL  serve ${tag}: ${e instanceof Error ? e.message : String(e)}`);
    } finally {
      await stopAll(procs);
    }
  };
  await group(false);
  await group(true);
}

rmSync(out, { recursive: true, force: true });
printTiming();
if (failed > 0) {
  console.error(`${failed} of ${total + configTotal + exploreTotal + siteTotal + serveTotal} outputs differ`);
  process.exit(1);
}
console.log(`All ${total + configTotal + exploreTotal + siteTotal + serveTotal} outputs identical`);
