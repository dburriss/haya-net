// Entry point for the Bun build of the Haya CLI: the TypeScript counterpart of `Haya.Tool` (src/Haya.Tool/Cli.fs).
// Rendering is F# from Haya.Core compiled to TypeScript by Fable into ./fable_output (see README.md);
// analysis is the TypeScript analyser in ./analyser.
import { existsSync } from "node:fs";
import { basename } from "node:path";
import yargs from "yargs";
import { hideBin } from "yargs/helpers";
import { AnalysisError } from "./analyser/analyser.ts";
import { analyseAllAsync } from "./analyser/analyseAsync.ts";
import * as Status from "./fable_output/Haya.Core/Status.ts";
import { busyOn, track, type Busy, type Sink } from "./status.ts";
import { toFableApps } from "./analyser/bridge.ts";
import type { TypeGraph } from "./fable_output/Haya.Core/Index.ts";
import type { App } from "./fable_output/Haya.Core/Model.ts";
import { ofArray } from "./fable_output/fable_modules/fable-library-ts.5.27.0/List.ts";
import {
  BackstageCommand,
  CrcCommand,
  DataFormat_Json,
  DataFormat_Yaml,
  DatadogCommand,
  DescribeCommand,
  LikeC4Command,
  LikeC4Layout_SingleFile,
  LikeC4Layout_SplitFiles,
  DiagramCommand,
  DiagramFormat,
  Detail,
} from "./fable_output/Haya.Core/Types.ts";
import { IO_write, IO_readAllText } from "./fable_output/Haya.Core/IO.ts";
import { apps as decodeApps, isDescribeFile } from "./fable_output/Haya.Core/Decode.ts";
import { apps as mergeApps } from "./fable_output/Haya.Core/Merge.ts";
import { serialize } from "./fable_output/Haya.Core/Describe.ts";
import { sprintMarkdown } from "./fable_output/Haya.Core/Crc.ts";
import { generateDiagram } from "./fable_output/Haya.Core/Diagram.ts";
import { generateCatalog } from "./fable_output/Haya.Core/Backstage.ts";
import { generateCatalog as generateDatadogCatalog } from "./fable_output/Haya.Core/Datadog.ts";
import { generate as generateLikeC4, writeAll as writeLikeC4 } from "./fable_output/Haya.Core/LikeC4.ts";
import { value as unwrap, type Option } from "./fable_output/fable_modules/fable-library-ts.5.27.0/Option.ts";
import * as Config from "./fable_output/Haya.Core/Config.ts";
import type { Resolved } from "./fable_output/Haya.Core/Config.ts";
import type { RepositorySettings } from "./fable_output/Haya.Core/Types.ts";
import { dispatch as dispatchExplore, dispatchSite, registerExplore, siteCommand } from "./explore/commands.ts";

type Format = "json" | "yaml";

const details = { systems: Detail.Systems, apps: Detail.Apps, components: Detail.Components, members: Detail.Members } as const;
// Same text as CliText.detailUsage in src/Haya.Tool/Cli.fs
const detailUsage =
  "Level of detail. systems (systems and how they connect), apps (the apps inside their systems), components (the classes inside the apps) or members (also each class's constructors, public members and dependencies). With -f html, components adds the classes to the explorer and members their constructors, members and dependencies; in the Mermaid diagram, members also draws the dependencies between classes (default: systems)";
// Same text as CliText.metricsUsage in src/Haya.Cli/Commands.fs
const metricsUsage =
  "Measure the size and complexity of the code (lines, cyclomatic and cognitive complexity) of each app and, with --detail members, of each annotated class";
// Same text as CliText.describeDetailUsage in src/Haya.Tool/Cli.fs
const describeDetailUsage =
  "Level of detail. apps (responsibilities, collaborators and the app), components (the same as apps today: classes are already named on each responsibility and collaborator) or members (adds each annotated class's constructors, public members and dependencies) (default: apps)";
/** The configuration for commands run here; a broken file or variable stops the command with its message. */
const loadConfig = (): Resolved => {
  const loaded = Config.load(process.cwd());
  if (loaded.tag === 1) {
    console.error(`Error: ${loaded.fields[0]}`);
    process.exit(1);
  }
  for (const w of loaded.fields[0].Warnings) console.error(`Warning: ${w}`);
  return loaded.fields[0];
};
/** A Fable option as a plain value or undefined. */
const opt = <T>(o: Option<T>): T | undefined => (o === undefined ? undefined : unwrap(o));
/** Command line values beat configuration: the flag, then the configured value for the command, then the built-in default. */
const pick = <T extends string>(flag: T | undefined, configured: string | undefined, fallback: T): T => flag ?? (configured as T | undefined) ?? fallback;
const dataFormat = (f: Format) => (f === "yaml" ? DataFormat_Yaml() : DataFormat_Json());
const defaultFile = (format: Format, name: string) => `./${name}.${format}`;

/**
 * The apps of one input: a haya describe file (json/yaml) or an analysed tsconfig.json / directory (one app or several, ADR027). With
 * `members`, the analyser also collects each annotated class's constructors and public members. The analysis runs in a Worker; the
 * sink shows its phase and gets the diagnostics (printed above the spinner on a terminal).
 */
const loadOne = async (inputPath: string, members: boolean, sink: Sink, repository: RepositorySettings, metrics = false): Promise<{ apps: App[]; typeGraphs: TypeGraph[] }> => {
  if (isDescribeFile(inputPath)) {
    if (!existsSync(inputPath)) throw new Error(`File not found: ${inputPath}`);
    const decoded = decodeApps(inputPath, IO_readAllText(inputPath));
    if (decoded.tag === 1) throw new Error(decoded.fields[0]);
    return { apps: Array.from(decoded.fields[0]), typeGraphs: [] };
  }
  // the metrics are rolled up from the annotated classes, so they are found whenever metrics are asked for (as `Inputs.loadOne` does)
  const { apps, diagnostics, typeGraphs } = toFableApps(await analyseAllAsync(inputPath, process.cwd(), members || metrics, sink.phase, metrics), repository);
  for (const d of diagnostics) sink.warn(`${d.isError ? "Error" : "Warning"}: ${d.message}`);
  const errors = diagnostics.filter((d) => d.isError);
  if (errors.length > 0) throw new Error(errors.map((d) => d.message).join("\n"));
  return { apps, typeGraphs };
};

/** Loads every input and merges them into one system; conflicts between inputs are warned about through the sink. */
const load = async (inputPaths: string[], members: boolean, sink: Sink, repository: RepositorySettings, metrics = false) => {
  const loaded: App[] = [];
  const typeGraphs: TypeGraph[] = [];
  for (const p of inputPaths) {
    const one = await loadOne(p, members, sink, repository, metrics);
    loaded.push(...one.apps);
    typeGraphs.push(...one.typeGraphs);
  }
  const [merged, warnings] = mergeApps(ofArray(loaded));
  for (const w of warnings) sink.warn(`Warning: ${w}`);
  return { apps: merged, typeGraphs };
};

/** What a renderer can give back instead of the text for the one output file: several files to write, or an error. */
type Rendered = string | { files: [string, string][] } | { error: string };

/** Load, render and write; prints the success message like `Haya.Tool` or an error with exit code 1. */
const exec = async (
  label: string,
  inputPaths: string[],
  outputPath: string,
  render: (apps: Awaited<ReturnType<typeof load>>["apps"], typeGraphs: TypeGraph[]) => Rendered,
  repository: RepositorySettings,
  members = false,
  busy: Busy = busyOn(),
  metrics = false,
) => {
  try {
    const names = inputPaths.map((p) => basename(p)).join(", ");
    // on a terminal a spinner on stderr while the inputs are analysed; off one nothing extra is printed
    const sink = busy(undefined, Status.analysingLabel(names));
    const loaded = await track(sink, () => ["Analysed " + names, undefined], `Analysing ${names} failed`, async () => ({
      ok: true as const,
      value: await load(inputPaths, members, sink, repository, metrics),
    }));
    if (!loaded.ok) return;
    const rendered = render(loaded.value.apps, loaded.value.typeGraphs);
    if (typeof rendered === "object" && "error" in rendered) {
      console.error(`Error: ${rendered.error}`);
      process.exitCode = 1;
      return;
    }
    const result = typeof rendered === "string" ? IO_write(outputPath, rendered) : writeLikeC4(ofArray(rendered.files));
    if (result.tag === 0) console.info(`${label} successfully generated from ${inputPaths.join(", ")}`);
    else {
      console.error(`Error: ${result.fields[0]}`);
      process.exitCode = 1;
    }
  } catch (e) {
    console.error(e instanceof AnalysisError ? `Error: ${e.message}` : `Error: ${e instanceof Error ? e.message : String(e)}`);
    process.exitCode = 1;
  }
};

const inputPath = (y: ReturnType<typeof yargs>) =>
  y.positional("inputPaths", {
    type: "string",
    array: true,
    demandOption: true,
    describe: "Path(s) to a tsconfig.json, a directory containing one, or a haya describe file (json/yaml). Several build one system",
  });

/** `haya config list | get | set | unset`, the same as Haya.Tool. */
const runConfig = (words: string[], isLocal: boolean, isGlobal: boolean, showOrigin: boolean) => {
  const fail = (message: string) => {
    console.error(`Error: ${message}`);
    process.exitCode = 1;
  };
  if (isLocal && isGlobal) return fail("Use either --local or --global, not both");
  const target = Config.targetFile(process.cwd(), isGlobal);
  const [action, key, value] = words;
  const loaded = () => {
    const r = Config.load(process.cwd());
    if (r.tag === 1) {
      fail(r.fields[0]);
      return undefined;
    }
    return r.fields[0];
  };
  if (action === "list" && words.length === 1) {
    const cfg = loaded();
    if (cfg) console.info(Array.from(Config.lines(cfg, showOrigin)).join("\n"));
  } else if (action === "get" && words.length === 2) {
    const result = isLocal || isGlobal ? Config.getFrom(target, key) : (() => { const cfg = loaded(); return cfg && Config.get$(cfg, key); })();
    if (!result) return;
    if (result.tag === 1) fail(result.fields[0]);
    else if (opt(result.fields[0]) === undefined) fail(`${key} is not set`);
    else console.info(opt(result.fields[0]));
  } else if (action === "set" && words.length === 3) {
    const r = Config.set$(target, key, value);
    r.tag === 0 ? console.info(`${key} = ${value} (${r.fields[0]})`) : fail(r.fields[0]);
  } else if (action === "unset" && words.length === 2) {
    const r = Config.unset(target, key);
    r.tag === 0 ? console.info(`Removed ${key} (${r.fields[0]})`) : fail(r.fields[0]);
  } else fail("Usage: haya config list | get <key> | set <key> <value> | unset <key>");
};

// The explore commands and `cache` come first, as in Haya.Tool; the generate commands follow.
await registerExplore(yargs(hideBin(Bun.argv)).scriptName("haya"), dispatchExplore)
  .command(
    "crc <inputPaths..>",
    "Generate Components, Responsibilities, and Collaborator documentation",
    (y) =>
      inputPath(y)
        .option("output-path", { alias: "o", type: "string", describe: "Path to output folder or file (default: ./CRC.md)" })
        .option("c4", { alias: "c", type: "count", describe: "Include diagram (markdown only). -c for C4 Level 1, -cc for C4 Level 2" }),
    (argv) => {
      const cfg = loadConfig();
      const out = argv["output-path"] ?? Config.outputPath(cfg, "crc", "./CRC.md");
      // -c decides when given; without it crc.diagram does
      const [l1, l2] = argv.c4 > 0 ? [true, argv.c4 > 1] : (opt(Config.crcDiagrams(cfg)) ?? [false, false]);
      const cmd = new CrcCommand(ofArray(argv.inputPaths), out, l1, l2, process.cwd());
      return exec("CRC", Array.from(cmd.InputPaths), cmd.OutputPath, (ds) => sprintMarkdown(cmd, ds), Config.repository(cfg));
    },
  )
  .command(
    "describe <inputPaths..>",
    "Generate Haya solution description",
    (y) =>
      inputPath(y)
        .option("output-path", { alias: "o", type: "string", describe: "Path to output folder or file (default: ./haya.json)" })
        .option("format", { alias: "f", choices: ["json", "yaml"] as const, describe: "Output format (default: json)" })
        .option("detail", { alias: "d", choices: ["apps", "components", "members"] as const, describe: describeDetailUsage })
        .option("metrics", { type: "boolean", describe: metricsUsage }),
    (argv) => {
      const cfg = loadConfig();
      const format = pick<Format>(argv.format, opt(Config.format(cfg, "describe", ofArray(["json", "yaml"]))), "json");
      const detail = pick<"apps" | "components" | "members">(argv.detail, opt(Config.text(cfg, "describe.detail")), "apps");
      const out = argv["output-path"] ?? Config.outputPath(cfg, "describe", defaultFile(format, "haya"));
      const cmd = new DescribeCommand(ofArray(argv.inputPaths), out, dataFormat(format), details[detail], process.cwd());
      return exec("Describe", Array.from(cmd.InputPaths), cmd.OutputPath, (ds) => serialize(cmd, ds), Config.repository(cfg), detail === "members", busyOn(), argv.metrics === true);
    },
  )
  .command(
    "backstage <inputPaths..>",
    "Generate Backstage catalog data",
    (y) =>
      inputPath(y)
        .option("output-path", { alias: "o", type: "string", describe: "Path to output folder or file (default: ./backstage.yaml)" })
        .option("format", { alias: "f", choices: ["json", "yaml"] as const, describe: "Output format (default: yaml)" }),
    (argv) => {
      const cfg = loadConfig();
      const format = pick<Format>(argv.format, opt(Config.format(cfg, "backstage", ofArray(["json", "yaml"]))), "yaml");
      const out = argv["output-path"] ?? Config.outputPath(cfg, "backstage", defaultFile(format, "backstage"));
      const cmd = new BackstageCommand(ofArray(argv.inputPaths), out, dataFormat(format), process.cwd());
      return exec("Backstage", Array.from(cmd.InputPaths), cmd.OutputPath, (ds) => generateCatalog(cmd, ds), Config.repository(cfg));
    },
  )
  .command(
    "datadog <inputPaths..>",
    "Generate Datadog Software Catalog entities (entity.datadog.yaml)",
    (y) =>
      inputPath(y)
        .option("output-path", { alias: "o", type: "string", describe: "Path to output folder or file (default: ./entity.datadog.yaml)" })
        .option("format", { alias: "f", choices: ["json", "yaml"] as const, describe: "Output format (default: yaml)" }),
    (argv) => {
      const cfg = loadConfig();
      const format = pick<Format>(argv.format, opt(Config.format(cfg, "datadog", ofArray(["json", "yaml"]))), "yaml");
      const out = argv["output-path"] ?? Config.outputPath(cfg, "datadog", defaultFile(format, "entity.datadog"));
      const cmd = new DatadogCommand(ofArray(argv.inputPaths), out, dataFormat(format), process.cwd());
      return exec("Datadog", Array.from(cmd.InputPaths), cmd.OutputPath, (ds) => generateDatadogCatalog(cmd, ds), Config.repository(cfg));
    },
  )
  .command(
    "likec4 <inputPaths..>",
    "Generate a LikeC4 model (.c4)",
    (y) =>
      inputPath(y)
        .option("output-path", { alias: "o", type: "string", describe: "Path to output file, or folder with --layout split (default: ./model.c4, or ./likec4 with --layout split)" })
        .option("layout", { choices: ["single", "split"] as const, describe: "single: one .c4 file. split: specification.c4, model.c4 and views.c4 in a folder (default: single)" })
        .option("system", { type: "string", describe: "Only this system, its apps and what they are directly connected to" }),
    (argv) => {
      const cfg = loadConfig();
      const split = argv.layout === "split";
      const out = argv["output-path"] ?? Config.outputPath(cfg, "likec4", split ? "./likec4" : "./model.c4");
      const cmd = new LikeC4Command(ofArray(argv.inputPaths), out, split ? LikeC4Layout_SplitFiles() : LikeC4Layout_SingleFile(), argv.system, process.cwd());
      return exec("LikeC4", Array.from(cmd.InputPaths), cmd.OutputPath, (ds) => {
        const r = generateLikeC4(cmd, ds);
        return r.tag === 0 ? { files: Array.from(r.fields[0]) as [string, string][] } : { error: r.fields[0] };
      }, Config.repository(cfg));
    },
  )
  .command(
    "diagram <inputPaths..>",
    "Generate diagram files",
    (y) =>
      inputPath(y)
        .option("output-path", { alias: "o", type: "string", describe: "Path to output folder or file (default: ./c4-system-context.mermaid, or ./diagram.html for -f html)" })
        .option("detail", { alias: "d", choices: ["systems", "apps", "components", "members"] as const, describe: detailUsage })
        .option("diagram-format", { alias: "f", choices: ["mermaid", "html"] as const, describe: "Diagram format. html is an interactive explorer (a self-contained page) (default: mermaid)" }),
    (argv) => {
      const cfg = loadConfig();
      const detail = pick<keyof typeof details>(argv.detail, opt(Config.text(cfg, "diagram.detail")), "systems");
      const format = pick<"mermaid" | "html">(argv["diagram-format"], opt(Config.format(cfg, "diagram", ofArray(["mermaid", "html"]))), "mermaid");
      const html = format === "html";
      const out = argv["output-path"] ?? Config.outputPath(cfg, "diagram", html ? "./diagram.html" : "./c4-system-context.mermaid");
      const cmd = new DiagramCommand(ofArray(argv.inputPaths), out, details[detail], html ? DiagramFormat.Html : DiagramFormat.Mermaid, Config.viewer(cfg), process.cwd());
      return exec("Diagram", Array.from(cmd.InputPaths), cmd.OutputPath, (ds) => generateDiagram(cmd, ds), Config.repository(cfg), detail === "members", busyOn(), html);
    },
  )
  .command(siteCommand(dispatchSite))
  .command(
    "config <words..>",
    "Get and set configuration (env vars, .haya/config.json, global config)",
    (y) =>
      y
        .positional("words", { type: "string", array: true, demandOption: true, describe: "list | get <key> | set <key> <value> | unset <key>" })
        .option("local", { type: "boolean", describe: "Read or write the nearest .haya/config.json (set and unset default to it; for a new file, the current directory)" })
        .option("global", { type: "boolean", describe: "Read or write the global file in the OS config directory (haya/config.json)" })
        .option("show-origin", { type: "boolean", describe: "With list: show which file or environment variable each value comes from" }),
    (argv) => runConfig(argv.words as string[], !!argv.local, !!argv.global, !!argv["show-origin"]),
  )
  .strictCommands()
  .demandCommand(1)
  .help()
  .parseAsync();
