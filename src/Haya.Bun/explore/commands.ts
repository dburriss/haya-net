// The explore commands (`<noun> ls | show | uses | used-by | impact`, `find`) and `cache build | clear` for the TypeScript CLI:
// the counterpart of src/Haya.Tool/Commands/Query.fs and the cache commands of Cli.fs. The flags and help text are those of
// src/Haya.Cli/Commands.fs (a test keeps the flag names equal). The answer itself is `QueryAnswer.answer` in Haya.Core.
//
// Exit codes: 0 answered (including `find` with no results); 1 usage error, unreadable input, internal error; 2 a name did not
// resolve or was ambiguous. Stdout carries only the answer; every note (building, staleness, warnings) goes to stderr.
import { existsSync } from "node:fs";
import { basename } from "node:path";
import type { Argv } from "yargs";
import * as Config from "../fable_output/Haya.Core/Config.ts";
import * as Index from "../fable_output/Haya.Core/Index.ts";
import * as Query from "../fable_output/Haya.Core/Query.ts";
import * as QueryAnswer from "../fable_output/Haya.Core/QueryAnswer.ts";
import * as QueryText from "../fable_output/Haya.Core/QueryText.ts";
import { fallbackNotice, filesOfPersisted } from "../fable_output/Haya.Core/Site.ts";
import { IO_combine, IO_write } from "../fable_output/Haya.Core/IO.ts";
import { Noun_App, Noun_Owner, Noun_Repo, Noun_System, Noun_Type, type Noun_$union } from "../fable_output/Haya.Core/Resolve.ts";
import { ofArray } from "../fable_output/fable_modules/fable-library-ts.5.27.0/List.ts";
import { value as unwrap, type Option } from "../fable_output/fable_modules/fable-library-ts.5.27.0/Option.ts";
import * as Cache from "./cache.ts";
import { settingsOf } from "../analyser/bridge.ts";
import * as Status from "../fable_output/Haya.Core/Status.ts";
import { busyOn, onBusy, saying, track, type Busy, type Start } from "../status.ts";
import { listen } from "./serve.ts";

// ------------------------------------------------------------------------------------------ definitions

/** The explore nouns, in the order of `Commands.nouns`: name, about, whether it has `impact`, whether it is rolled up (takes `--expand`). */
const nouns = [
  { name: "system", about: "Explore systems", impact: true, rolledUp: true },
  { name: "app", about: "Explore apps", impact: true, rolledUp: false },
  { name: "owner", about: "Explore owners (the teams named on apps and systems)", impact: false, rolledUp: true },
  { name: "repo", about: "Explore repositories (the repositories named on apps)", impact: false, rolledUp: true },
  { name: "type", about: "Explore types (the classes inside apps)", impact: false, rolledUp: false },
] as const;

const nounOf = { system: Noun_System, app: Noun_App, owner: Noun_Owner, repo: Noun_Repo, type: Noun_Type } as const;

const flagNames = new Set<string>();

type Builder = Argv<any>;

/** A string flag; repeated, it is an array (never greedy, so a term after it stays a term). */
const text = (y: Builder, name: string, describe: string, extra: Record<string, unknown> = {}): Builder => {
  flagNames.add(name);
  return y.option(name, { type: "string", describe, ...extra });
};
const flag = (y: Builder, name: string, describe: string): Builder => {
  flagNames.add(name);
  return y.option(name, { type: "boolean", describe });
};

const cacheDirOption = (y: Builder) => text(y, "cache", "Cache directory (default: .haya/cache, or cache.path in config)");

/** The flags every explore verb shares. */
const shared = (y: Builder): Builder => {
  let r = text(y, "format", "Output format. auto | text | compact | json (default: auto, which is compact when the output is redirected and text on a terminal)", {
    choices: ["auto", "text", "compact", "json"],
  });
  r = flag(r, "json", "Shorthand for --format json");
  r = cacheDirOption(r);
  r = text(
    r,
    "input",
    "Solution or haya describe file to build the cache from when there is none yet. Can be repeated (default: cache.inputs from config, then the single tsconfig.json in the current directory)",
  );
  r = flag(r, "refresh", "Rebuild the cache from its inputs before answering");
  return flag(r, "ids", "Text format only: show ids next to names");
};

const repeatable = (y: Builder, name: string, help: string) => text(y, name, `${help}. Can be repeated (any of them matches)`);

/** The filters of `ls` and `find`. Every noun gets the flags; one it lacks is rejected with the reason (see `Query.ls`). */
const filters = (y: Builder): Builder => {
  let r = repeatable(y, "system", "Only things in this system (not for systems)");
  r = repeatable(r, "owner", "Only things owned by this team (not for owners)");
  r = repeatable(r, "repo", "Only things in this repository: its url, org/repo or the repository name (not for repos and types)");
  r = repeatable(r, "lifecycle", "Only apps and types in apps with this lifecycle (not for systems, owners and repos)");
  r = repeatable(r, "tier", "Only apps and types in apps with this tier (not for systems, owners and repos)");
  r = repeatable(r, "kind", "Only apps of this kind, such as api, worker or database (apps only)");
  r = repeatable(r, "tech", "Only apps using this technology (apps only)");
  r = repeatable(r, "tag", "Only apps and types with this tag (not for systems, owners and repos)");
  r = flag(r, "unused", "Only apps that no other app depends on: used-by is 0 (apps only)");
  r = flag(r, "no-uses", "Only apps that depend on no other app: uses is 0 (apps only)");
  r = flag(r, "edges", "Add the names each app uses, as `app uses` lists them (apps only)");
  return repeatable(r, "app", "Only types in this app, App or System/App (types only)");
};

/** `--sort`, `--asc` and `--desc` of `ls` and `find` (ADR038): the order, instead of by name or relevance. */
const sorting = (y: Builder): Builder => {
  let r = text(
    y,
    "sort",
    "Order by this instead of by name or relevance: name, density (cognitive complexity per 100 lines of code), density-cc (cyclomatic), worst (worst single method), size (lines of code), types, annotated (share of the code that is annotated). Metrics are for systems and apps; things with no measure come last",
    { choices: [...Query.SortKeyModule_names] },
  );
  r = flag(r, "asc", "With --sort: lowest first (the default for name is A to Z)");
  return flag(r, "desc", "With --sort: highest first (the default for the metric keys), or Z to A for name");
};

const nameArg = (y: Builder, noun: string): Builder =>
  y.positional("name", {
    type: "string",
    demandOption: true,
    describe: `The ${noun}: a name, or System/App to pick one of several with the same name. A name with spaces needs quotes`,
  });

// The builder of each verb: one function per verb so the whole set of flags can be listed without parsing a command line.
const lsBuilder = (v: Builder): Builder => {
  let b = v.positional("terms", { type: "string", array: true, describe: "Rank by these terms instead of listing by name" });
  b = sorting(filters(b));
  b = text(b, "limit", "Show at most this many");
  b = text(b, "offset", "Skip this many first (with --limit, to page)");
  return shared(b);
};
const showBuilder = (noun: string) => (v: Builder): Builder => {
  const b = nameArg(v, noun);
  return shared(noun === "type" ? flag(b, "full", "Compact format: also list every member, responsibility and dependency (text always shows them)") : b);
};
const relationBuilder = (noun: string, rolledUp: boolean) => (v: Builder): Builder => {
  let b = nameArg(v, noun);
  b = text(b, "depth", "How many steps to follow: 1 (default), 2, more, or all for the whole chain. For the apps and teams a failure reaches, use impact");
  b = text(
    b,
    "edges",
    "Link kinds to follow: contains, references, inherits, uses, collaborates (comma separated; default: an app's collaborations, a type's component dependencies)",
  );
  return shared(rolledUp ? flag(b, "expand", "List the app-to-app edges behind each rolled-up line") : b);
};
const impactBuilder = (noun: string) => (v: Builder): Builder =>
  shared(flag(nameArg(v, noun), "through-events", "Also follow events: apps that consume from a queue an affected app publishes to are affected too"));
const findBuilder = (v: Builder): Builder =>
  shared(sorting(filters(v.positional("terms", { type: "string", array: true, describe: "What to search for; optional when a filter is given (lists what matches the filters)" }))));
const cacheBuildBuilder = (v: Builder): Builder => {
  const b = v.positional("inputPaths", {
    type: "string",
    array: true,
    describe:
      "tsconfig.json files, directories containing one and/or haya describe files (json/yaml) to cache. Several can be given; one tsconfig.json is one app (or several, ADR027). Default: cache.inputs from config, then the single tsconfig.json in the current directory",
  });
  return text(cacheDirOption(b), "search", "Search mode: lexical (default) | hybrid (.NET tool only: this CLI supports lexical)", { choices: ["lexical", "hybrid"] });
};

const siteGenerateBuilder = (v: Builder): Builder => {
  let b = text(v, "output-path", "Path to the output folder (default: ./site)", { alias: "o" });
  b = cacheDirOption(b);
  b = text(
    b,
    "input",
    "Solution or haya describe file to build the cache from when there is none yet. Can be repeated (default: cache.inputs from config, then the single tsconfig.json in the current directory)",
  );
  return flag(b, "refresh", "Rebuild the cache from its inputs before generating");
};

const siteServeBuilder = (v: Builder): Builder => {
  flagNames.add("port");
  let b = v.option("port", { type: "number", describe: "Port to listen on, 1 to 65535 (default: 8080)" });
  b = text(b, "host", "Address to listen on (default: 127.0.0.1, so localhost only unless given)");
  b = flag(b, "cors", "Send Access-Control-Allow-Origin: * and answer preflight requests (default: off)");
  b = cacheDirOption(b);
  b = text(
    b,
    "input",
    "Solution or haya describe file to build the cache from when there is none yet. Can be repeated (default: cache.inputs from config, then the single tsconfig.json in the current directory)",
  );
  return flag(b, "refresh", "Rebuild the cache from its inputs before serving");
};

/** `--port`: 1 to 65535 (default 8080); 0, which would pick a free port, is not allowed on the command line. */
export const parsePort = (v: unknown): { ok: true; value: number } | { ok: false; error: string } => {
  if (v === undefined) return { ok: true, value: 8080 };
  const n = typeof v === "number" ? v : Number(String(v));
  return Number.isInteger(n) && n >= 1 && n <= 65535 ? { ok: true, value: n } : { ok: false, error: `Invalid port '${String(v)}'. Use a number from 1 to 65535` };
};

/** The `site` command group: `generate` and `serve`; `run` gets the subcommand name and what yargs parsed. */
export const siteCommand = (run: (sub: "generate" | "serve", argv: Flags) => void | Promise<void>) => ({
  command: "site",
  describe: "Browse owners, systems and apps as a site",
  builder: (y: Builder): Builder =>
    y.command("generate", "Write a static html and json site (owners, systems, apps and the explorer) from the cache", siteGenerateBuilder, (argv) => run("generate", argv as Flags))
      .command("serve", "Serve the site from memory over http, rebuilding when the cache goes stale", siteServeBuilder, (argv) => run("serve", argv as Flags))
      .demandCommand(1),
  handler: () => {},
});

/** Every long flag the commands here define (for the test that keeps them equal to `Commands.fs`). */
export const allFlagNames = (probe: () => Builder): Set<string> => {
  flagNames.clear();
  for (const n of nouns) {
    for (const b of [lsBuilder, showBuilder(n.name), relationBuilder(n.name, n.rolledUp), impactBuilder(n.name)]) b(probe());
  }
  for (const b of [findBuilder, cacheBuildBuilder, cacheDirOption, siteGenerateBuilder, siteServeBuilder]) b(probe());
  return new Set(flagNames);
};

/** The full command tree here. `run` is called with the noun (none for find), the verb and what yargs parsed. */
export const registerExplore = (y: Builder, run: (noun: string | undefined, verb: string, argv: Flags) => void | Promise<void>): Builder => {
  let root = y;
  for (const n of nouns) {
    root = root.command(
      n.name,
      n.about,
      (ny) => {
        let r = ny
          .command("ls [terms..]", `List ${n.name}s, by name or ranked by the search terms`, lsBuilder, (argv) => run(n.name, "ls", argv as Flags))
          .command("show <name>", `Show what is known about this ${n.name}`, showBuilder(n.name), (argv) => run(n.name, "show", argv as Flags));
        for (const [verb, about] of [["uses", `Show what the ${n.name} uses`], ["used-by", `Show what uses the ${n.name}`]] as const) {
          r = r.command(`${verb} <name>`, about, relationBuilder(n.name, n.rolledUp), (argv) => run(n.name, verb, argv as Flags));
        }
        if (n.impact) {
          r = r.command("impact <name>", `Show what breaks, and which teams are affected, if the ${n.name} goes down`, impactBuilder(n.name), (argv) =>
            run(n.name, "impact", argv as Flags),
          );
        }
        return r.demandCommand(1);
      },
      () => {},
    );
  }
  root = root.command("find [terms..]", "Search systems, apps, owners, repos and types for some terms", findBuilder, (argv) => run(undefined, "find", argv as Flags));
  return root.command(
    "cache",
    "Manage the cache the explore commands read (default .haya/cache)",
    (cy) =>
      cy
        .command(
          "build [inputPaths..]",
          "Build the code and architecture cache that coding agents query (default .haya/cache)",
          cacheBuildBuilder,
          (argv) => run("cache", "build", argv as Flags),
        )
        .command("clear", "Delete the cache directory (only when it holds an index.json)", cacheDirOption, (argv) => run("cache", "clear", argv as Flags))
        .demandCommand(1),
    () => {},
  );
};

// ------------------------------------------------------------------------------------------ mapping

/** What yargs parsed: flags by their long name, positionals by theirs. */
export type Flags = Record<string, unknown>;

const many = (f: Flags, key: string): string[] => {
  const v = f[key];
  return v === undefined ? [] : (Array.isArray(v) ? v : [v]).map(String);
};
const str = (f: Flags, key: string): string | undefined => {
  const v = many(f, key);
  return v.length === 0 ? undefined : v[v.length - 1];
};
const isOn = (f: Flags, key: string): boolean => f[key] === true;

/** A whole number of 0 or more, as the .NET parser takes it (`Int32.TryParse`, no negatives). */
const count = (key: string, f: Flags): Result<number | undefined> => {
  const s = str(f, key);
  if (s === undefined) return { ok: true, value: undefined };
  const n = /^\s*\+?\d+\s*$/.test(s) ? Number(s.trim()) : NaN;
  return Number.isInteger(n) && n <= 2147483647 ? { ok: true, value: n } : { ok: false, error: `--${key} needs a whole number of 0 or more, got '${s}'` };
};

type Result<T> = { ok: true; value: T } | { ok: false; error: string };

/** `--edges`: the link kinds to follow, comma separated or repeated. */
export const parseEdges = (values: string[]): Result<Index.LinkKind_$union[]> => {
  const kinds = ["contains", "references", "inherits", "uses", "collaborates"];
  const parsed: Index.LinkKind_$union[] = [];
  for (const v of values.flatMap((x) => x.split(","))) {
    const k = Index.LinkKindModule_tryParse(v);
    if (k === undefined) return { ok: false, error: `Unknown edge kind '${v}'. Use: ${kinds.join(", ")}` };
    parsed.push(unwrap(k));
  }
  return { ok: true, value: parsed };
};

const filtersOf = (f: Flags) =>
  new Query.Filters(
    ofArray(many(f, "system")),
    ofArray(many(f, "owner")),
    ofArray(many(f, "repo")),
    ofArray(many(f, "lifecycle")),
    ofArray(many(f, "tier")),
    ofArray(many(f, "kind")),
    ofArray(many(f, "tech")),
    ofArray(many(f, "app")),
    ofArray(many(f, "tag")),
    isOn(f, "unused"),
    isOn(f, "no-uses"),
    isOn(f, "edges"),
  );

/** `--sort` with `--asc` or `--desc`: the key and the direction (undefined: the key's default). The direction without a key, and both directions, are refused. */
const sortOf = (f: Flags): Result<{ sort: Query.SortKey_$union | undefined; descending: boolean | undefined }> => {
  const asc = isOn(f, "asc");
  const desc = isOn(f, "desc");
  if (asc && desc) return { ok: false, error: "--asc and --desc cannot be used together." };
  const descending = desc ? true : asc ? false : undefined;
  const key = str(f, "sort");
  if (key === undefined) return descending === undefined ? { ok: true, value: { sort: undefined, descending: undefined } } : { ok: false, error: "--asc and --desc need --sort." };
  const parsed = Query.SortKeyModule_parse(key);
  return parsed.tag === 1 ? { ok: false, error: parsed.fields[0] } : { ok: true, value: { sort: parsed.fields[0], descending } };
};

/** An explore command as the CLI runs it: what to answer and where the index comes from. */
export interface ExploreRequest {
  ask: QueryAnswer.Request;
  cacheDir: string | undefined;
  inputs: string[];
  refresh: boolean;
}

/** Maps the flags of `<noun> <verb>` (or `find`, with no noun) to a request; an error is a usage mistake. */
export const mapRequest = (noun: keyof typeof nounOf | undefined, verb: string, f: Flags): Result<ExploreRequest> => {
  const name = str(f, "name") ?? "";
  const verbOf = (): Result<QueryAnswer.Verb_$union> => {
    switch (verb) {
      case "ls": {
        const limit = count("limit", f);
        if (!limit.ok) return limit;
        const offset = count("offset", f);
        if (!offset.ok) return offset;
        const order = sortOf(f);
        if (!order.ok) return order;
        return { ok: true, value: QueryAnswer.Verb_Ls(ofArray(many(f, "terms")), filtersOf(f), limit.value, offset.value ?? 0, order.value.sort, order.value.descending) };
      }
      case "find": {
        const order = sortOf(f);
        if (!order.ok) return order;
        return { ok: true, value: QueryAnswer.Verb_Find(ofArray(many(f, "terms")), filtersOf(f), order.value.sort, order.value.descending) };
      }
      case "show":
        return { ok: true, value: QueryAnswer.Verb_Show(name, isOn(f, "full")) };
      case "uses":
      case "used-by": {
        const edges = parseEdges(many(f, "edges"));
        if (!edges.ok) return edges;
        const depthText = str(f, "depth");
        const depth = depthText === undefined ? undefined : Query.parseDepth(depthText);
        if (depth !== undefined && depth.tag === 1) return { ok: false, error: depth.fields[0] };
        const way = verb === "uses" ? Index.Way_Out() : Index.Way_In();
        return { ok: true, value: QueryAnswer.Verb_Relation(way, name, new Query.RelationOptions(depth === undefined ? 1 : depth.fields[0], ofArray(edges.value), isOn(f, "expand"))) };
      }
      case "impact":
        return { ok: true, value: QueryAnswer.Verb_Impact(name, isOn(f, "through-events")) };
      default:
        return { ok: false, error: `Unknown verb '${verb}'` };
    }
  };
  const v = verbOf();
  if (!v.ok) return v;
  return {
    ok: true,
    value: {
      ask: new QueryAnswer.Request(noun === undefined ? undefined : (nounOf[noun]() as Noun_$union), v.value, str(f, "format"), isOn(f, "json"), isOn(f, "ids")),
      cacheDir: str(f, "cache"),
      inputs: many(f, "input"),
      refresh: isOn(f, "refresh"),
    },
  };
};

// ------------------------------------------------------------------------------------------ running

export interface Answer {
  code: number;
  out: string;
  err: string;
}

const failure = (message: string): Answer => ({ code: 1, out: "", err: `Error: ${message}` });

const opt = <T>(o: Option<T>): T | undefined => (o === undefined ? undefined : unwrap(o));

/** The configuration of a directory; its warnings go to `say`. */
export const configOf = (cwd: string, say: (line: string) => void): Result<Config.Resolved> => {
  const loaded = Config.load(cwd);
  if (loaded.tag === 1) return { ok: false, error: loaded.fields[0] };
  for (const w of loaded.fields[0].Warnings) say(`Warning: ${w}`);
  return { ok: true, value: loaded.fields[0] };
};

/**
 * Loads (or first builds) the index, answers `req` and reports what to print. `say` takes the stderr notes (building,
 * staleness); `start` shows the build (the spinner on a terminal; plain `say` lines by default). `redirected` is whether stdout is redirected (selects compact for `--format auto`).
 */
export const execute = async (
  say: (line: string) => void,
  redirected: boolean,
  cwd: string,
  req: ExploreRequest,
  start: Start = saying(say),
): Promise<Answer> => {
  const cfg = configOf(cwd, say);
  if (!cfg.ok) return failure(cfg.error);
  const dir = req.cacheDir ?? opt(Config.text(cfg.value, "cache.path")) ?? Cache.defaultDir;
  const store = await Cache.loadOrBuild(dir, req.refresh, cwd, req.inputs, Array.from(Config.list(cfg.value, "cache.inputs")), say, start, settingsOf(cfg.value));
  if (!store.ok) return failure(store.error);
  const s = store.value;
  // a note, never a rebuild: only the first build and --refresh build
  if (!s.built) {
    const stale = Cache.staleNote(s.persisted);
    if (stale) say(stale);
  }
  const age = Cache.age(s.persisted.CreatedAt);
  const entities = Cache.entityCount(s);
  const empty = Cache.emptyNote(age, entities);
  if (empty) say(empty);
  const format = QueryAnswer.formatOf(req.ask.Format, req.ask.Json, redirected);
  const header = QueryText.Compact_header(age, entities);
  // Ferret is .NET only: no ranking, so Query scores the terms itself
  const answered = QueryAnswer.answer(s.index, header, () => undefined, format, req.ask);
  return { code: answered.Code, out: answered.Out, err: answered.Err };
};

/** Prints an answer: the answer to stdout, errors to stderr; sets the exit code. */
const print = (a: Answer) => {
  if (a.out !== "") process.stdout.write(a.out + "\n");
  if (a.err !== "") process.stderr.write(a.err + "\n");
  process.exitCode = a.code;
};

const say = (line: string) => process.stderr.write(line + "\n");

/** `haya cache build`: the inputs, else `cache.inputs`, else the single tsconfig.json in the current directory. */
export const cacheBuild = async (f: Flags, cwd: string, busy: Busy = busyOn()): Promise<Answer> => {
  const cfg = configOf(cwd, say);
  if (!cfg.ok) return failure(cfg.error);
  const search = (str(f, "search") ?? "lexical").toLowerCase();
  if (search === "hybrid") return failure("hybrid search needs the .NET tool; the TypeScript CLI supports lexical only");
  if (search !== "lexical") return failure(`Unknown --search '${search}'. Use lexical | hybrid`);
  const dir = str(f, "cache") ?? opt(Config.text(cfg.value, "cache.path")) ?? Cache.defaultDir;
  const configured = Array.from(Config.list(cfg.value, "cache.inputs"));
  const tsconfig = `${cwd}/tsconfig.json`;
  const explicit = many(f, "inputPaths");
  const inputs = explicit.length > 0 ? explicit : configured.length > 0 ? configured : (existsSync(tsconfig) ? [tsconfig] : []);
  if (inputs.length === 0) {
    return failure("No inputs: pass tsconfig.json files or describe files, set cache.inputs, or run in a directory with a tsconfig.json");
  }
  const started = performance.now();
  // on a terminal the spinner; off one `cache build` prints nothing on stderr (but the analysis warnings), as before
  const sink = busy(undefined, Status.buildingLine(ofArray(inputs.map((p) => basename(p)))));
  const built = await track(
    sink,
    (store: Cache.Store): [string, string | undefined] => [Status.cachedLine(Cache.entityCount(store), Status.seconds(performance.now() - started)), undefined],
    "Building the cache failed",
    () => Cache.build(dir, cwd, inputs, sink.warn, search, sink.phase, settingsOf(cfg.value)),
  );
  if (!built.ok) return failure(built.error);
  const links = Array.from(built.value.index.Links).length;
  return { code: 0, out: `Cached ${Cache.entityCount(built.value)} entities, ${links} links (${search} search) in ${Math.round(performance.now() - started)} ms -> ${dir}`, err: "" };
};

/** `haya cache clear`: a refusal is exit 1 with a message; "nothing to clear" is a success. */
export const cacheClear = (f: Flags, cwd: string): Answer => {
  const cfg = configOf(cwd, say);
  if (!cfg.ok) return failure(cfg.error);
  const dir = str(f, "cache") ?? opt(Config.text(cfg.value, "cache.path")) ?? Cache.defaultDir;
  const r = Cache.clear(dir);
  return r.tag === "cleared"
    ? { code: 0, out: `Cleared ${dir}`, err: "" }
    : r.tag === "nothing"
      ? { code: 0, out: `Nothing to clear (${dir})`, err: "" }
      : failure(r.reason);
};

/** What `site generate` and `site serve` start from: the config, the cache as the explore commands load it, and how to rebuild it. */
const openSiteSource = async (f: { cache?: string; inputs: string[]; refresh: boolean }, cwd: string, start: Start) => {
  const cfg = configOf(cwd, say);
  if (!cfg.ok) return failure(cfg.error);
  const dir = f.cache ?? opt(Config.text(cfg.value, "cache.path")) ?? Cache.defaultDir;
  const configured = Array.from(Config.list(cfg.value, "cache.inputs"));
  const store = await Cache.loadOrBuild(dir, f.refresh, cwd, f.inputs, configured, say, start, settingsOf(cfg.value));
  if (!store.ok) return failure(store.error);
  const s = store.value;
  if (!s.built) {
    const stale = Cache.staleNote(s.persisted);
    if (stale) say(stale);
  }
  const empty = Cache.emptyNote(Cache.age(s.persisted.CreatedAt), Cache.entityCount(s));
  if (empty) say(empty);
  return {
    config: cfg.value,
    store: s,
    // the rebuild-on-request path has no spinner: plain lines, and the analysis runs in a Worker so the server stays responsive
    rebuild: () => Cache.loadOrBuild(dir, true, cwd, f.inputs, configured, say, saying(say), settingsOf(cfg.value)),
  };
};

/** `haya site generate`: the cache as the explore commands load it, then every file of the site under the output folder. */
export const siteGenerate = async (f: Flags, cwd: string, start: Start = saying(say)): Promise<Answer> => {
  const src = await openSiteSource({ cache: str(f, "cache"), inputs: many(f, "input"), refresh: isOn(f, "refresh") }, cwd, start);
  if ("code" in src) return src;
  const made = filesOfPersisted(Config.viewer(src.config), src.store.persisted, src.store.index);
  if (made.tag === 1) return failure(made.fields[0]);
  const files = Array.from(made.fields[0]);
  const folder = str(f, "output-path") ?? Config.outputPath(src.config, "site", "./site");
  for (const [path, content] of files) IO_write(IO_combine(folder, path), content);
  const notice = opt(fallbackNotice(src.store.persisted));
  return { code: 0, out: `Wrote ${files.length} files to ${folder}`, err: notice === undefined ? "" : `Note: ${notice}` };
};

export interface ServeArgs {
  cwd: string;
  cache?: string;
  inputs: string[];
  refresh: boolean;
  host: string;
  /** 0 picks a free port (the command line rejects it). */
  port: number;
  cors: boolean;
  /** Called with the URL once listening. */
  onListening?: (url: string) => void;
  /** How the first build reports (default: plain lines on stderr). */
  start?: Start;
}

export interface ServeHandle {
  /** 0 while serving; 1 when it could not start (`err` says why). */
  code: number;
  err: string;
  url: string;
  port: number;
  stop(): void;
}

/**
 * Opens the cache and starts serving the site (`haya site serve`). Notes go to stderr. Does not block: the returned handle
 * is stopped with `stop()`. A failure to start has `code` 1, a message in `err` and a no-op `stop`.
 */
export const serveSite = async (a: ServeArgs): Promise<ServeHandle> => {
  const failed = (message: string): ServeHandle => ({ code: 1, err: `Error: ${message}`, url: "", port: 0, stop: () => {} });
  try {
    const src = await openSiteSource({ cache: a.cache, inputs: a.inputs, refresh: a.refresh }, a.cwd, a.start ?? saying(say));
    if ("code" in src) return { code: 1, err: src.err, url: "", port: 0, stop: () => {} };
    let serving;
    try {
      serving = listen({ viewer: Config.viewer(src.config), store: src.store, rebuild: src.rebuild, host: a.host, port: a.port, cors: a.cors, say });
    } catch (e) {
      return failed(e instanceof Error ? e.message : String(e));
    }
    a.onListening?.(serving.url);
    return { code: 0, err: "", url: serving.url, port: serving.port, stop: serving.stop };
  } catch (e) {
    return failed(e instanceof Error ? e.message : String(e));
  }
};

/** Runs whatever `registerExplore` was asked for and sets the exit code. */
export const dispatch = async (noun: string | undefined, verb: string, f: Flags): Promise<void> => {
  try {
    const cwd = process.cwd();
    if (noun === "cache") return print(verb === "build" ? await cacheBuild(f, cwd) : cacheClear(f, cwd));
    const req = mapRequest(noun as keyof typeof nounOf | undefined, verb, f);
    if (!req.ok) return print(failure(req.error));
    print(await execute(say, !process.stdout.isTTY, cwd, req.value, onBusy()));
  } catch (e) {
    print(failure(e instanceof Error ? e.message : String(e)));
  }
};

/** Runs `site generate` or `site serve` and sets the exit code. */
export const dispatchSite = async (sub: "generate" | "serve", f: Flags): Promise<void> => {
  if (sub === "serve") {
    const port = parsePort(f["port"]);
    if (!port.ok) return print(failure(port.error));
    const handle = await serveSite({
      start: onBusy(),
      cwd: process.cwd(),
      cache: str(f, "cache"),
      inputs: many(f, "input"),
      refresh: isOn(f, "refresh"),
      host: str(f, "host") ?? "127.0.0.1",
      port: port.value,
      cors: isOn(f, "cors"),
      onListening: (url) => process.stdout.write(`Serving site at ${url} (Ctrl-C to stop)\n`),
    });
    if (handle.code !== 0) return print({ code: handle.code, out: "", err: handle.err });
    // a clean stop on Ctrl-C or SIGTERM; the listening server keeps the process alive until then
    const stop = () => {
      handle.stop();
      process.exit(0);
    };
    process.on("SIGINT", stop);
    process.on("SIGTERM", stop);
    return;
  }
  try {
    print(await siteGenerate(f, process.cwd(), onBusy()));
  } catch (e) {
    print(failure(e instanceof Error ? e.message : String(e)));
  }
};
