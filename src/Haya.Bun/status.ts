// The status shown on stderr while a slow command runs: a spinner with a phase label on a terminal, plain lines
// otherwise. Mirrors src/Haya.Tool/Busy.fs (same semantics, same bytes); the pure text comes from Haya.Core Status
// (compiled by Fable). Never touches stdout.
import * as Status from "./fable_output/Haya.Core/Status.ts";
import { ofArray } from "./fable_output/fable_modules/fable-library-ts.5.27.0/List.ts";

/** Everything the spinner needs from a terminal: a record of values and functions, so tests can fake it. */
export interface Terminal {
  write: (s: string) => void;
  width: () => number;
  isTty: boolean;
  supportsColour: boolean;
  unicode: boolean;
}

/** The slice of a stream (process.stderr) that stderrTerminal reads. */
export interface TerminalStream {
  isTTY?: boolean;
  columns?: number;
  write: (s: string) => unknown;
}

export interface TerminalOptions {
  /** The `--no-color` flag. */
  noColor?: boolean;
}

const nonEmpty = (v: string | undefined) => (v !== undefined && v !== "" ? v : undefined);

function isUtf8Locale(env: Record<string, string | undefined>): boolean {
  const locale = nonEmpty(env.LC_ALL) ?? nonEmpty(env.LC_CTYPE) ?? nonEmpty(env.LANG);
  if (locale === undefined) return true; // no locale at all counts as Unicode, as Flap.Console does
  const dot = locale.indexOf(".");
  if (dot < 0) return true; // "C" / "POSIX" without a charset: Unicode, as Flap.Console does
  const charset = locale.slice(dot + 1).split("@")[0].toLowerCase();
  return charset === "utf-8" || charset === "utf8";
}

/**
 * The stderr terminal from the environment and the stream. Colour only on a TTY that is not TERM=dumb, with NO_COLOR
 * unset or empty, CLICOLOR not "0" and `--no-color` not given. Glyphs are ASCII for TERM=linux/dumb and non-UTF-8 locales.
 */
export function stderrTerminal(
  env: Record<string, string | undefined>,
  stream: TerminalStream,
  options: TerminalOptions = {},
): Terminal {
  const isTty = stream.isTTY === true;
  const term = (env.TERM ?? "").toLowerCase();
  const dumb = term === "dumb";
  const supportsColour =
    isTty && !dumb && nonEmpty(env.NO_COLOR) === undefined && env.CLICOLOR !== "0" && options.noColor !== true;
  const unicode = term !== "linux" && !dumb && isUtf8Locale(env);
  return {
    write: (s) => void stream.write(s),
    width: () => (typeof stream.columns === "number" && stream.columns > 0 ? stream.columns : 80),
    isTty,
    supportsColour,
    unicode,
  };
}

/** Repeats `cb`; `stop` ends it. Injected so tests never sleep. */
export type Ticker = (cb: () => void) => { stop(): void };

/** Runs `restore` if the process is interrupted or exits while the spinner is active; `dispose` unregisters. */
export type Guard = (restore: () => void) => { dispose(): void };

/** The real ticker: every `ms` (80 by default) with setInterval. */
export const every =
  (ms = 80): Ticker =>
  (cb) => {
    const id = setInterval(cb, ms);
    return { stop: () => clearInterval(id) };
  };

/**
 * The real guard: restores the cursor on SIGINT and on exit. It never cancels the interrupt: after restoring, SIGINT still
 * ends the process (exit 130) unless another SIGINT listener is registered. Only effective while the event loop is free:
 * a synchronous analysis on the main thread blocks the SIGINT handler and the ticker, which is why the analysis moves to a
 * Worker (step 4).
 */
export const interruptGuard: Guard = (restore) => {
  const onSigint = () => {
    restore();
    if (process.listenerCount("SIGINT") <= 1) process.exit(130);
  };
  const onExit = () => restore();
  process.on("SIGINT", onSigint);
  process.on("exit", onExit);
  return {
    dispose: () => {
      process.off("SIGINT", onSigint);
      process.off("exit", onExit);
    },
  };
};

/**
 * `phase` changes the label; `warn` prints a line above the spinner; `succeed(ttyText, plainText)` and `fail(text)` end it
 * once (a second call is ignored). Off a terminal `succeed` prints `plainText` if given and `fail` prints nothing.
 */
export interface Sink {
  phase: (label: string) => void;
  warn: (line: string) => void;
  succeed: (ttyText: string, plainText?: string) => void;
  fail: (text: string) => void;
}

export interface BusyOptions {
  terminal: Terminal;
  ticker: Ticker;
  guard: Guard;
  /** The TERM variable. */
  term: string | undefined;
  /** The line printed off a terminal when work begins. */
  plainStart?: string;
  /** The initial label. */
  label?: string;
}

const paint = (colour: boolean, code: number, text: string) => (colour ? `\u001b[${code}m${text}\u001b[0m` : text);

export function createBusy(opts: BusyOptions): Sink {
  const { terminal } = opts;
  if (!Status.animates(terminal.isTty, opts.term)) {
    if (opts.plainStart !== undefined) terminal.write(opts.plainStart + "\n");
    return {
      phase: () => {},
      warn: (line) => terminal.write(line + "\n"),
      succeed: (_tty, plain) => {
        if (plain !== undefined) terminal.write(plain + "\n");
      },
      fail: () => {},
    };
  }

  const frames = Array.from(Status.frames(terminal.unicode));
  let n = 0;
  let text = opts.label ?? "";
  let finished = false;
  const draw = () => {
    const frame = frames[n % frames.length];
    n++;
    terminal.write(Status.frameLine(terminal.width(), frame, text));
  };

  terminal.write(Status.hideCursor);
  const guard = opts.guard(() => {
    if (!finished) terminal.write(Status.showCursor);
  });
  draw();
  const ticker = opts.ticker(() => {
    if (!finished) draw();
  });

  const finish = (ok: boolean, message: string) => {
    if (finished) return;
    finished = true;
    ticker.stop();
    guard.dispose();
    const symbol = ok
      ? paint(terminal.supportsColour, 32, terminal.unicode ? "✔" : "OK")
      : paint(terminal.supportsColour, 31, terminal.unicode ? "✘" : "x");
    terminal.write(Status.finalLine(symbol, message));
  };

  return {
    phase: (label) => {
      text = label;
    },
    // clear the spinner line first; the next frame is drawn below the warning
    warn: (line) => terminal.write(Status.clearLine + line + "\n"),
    succeed: (tty) => finish(true, tty),
    fail: (msg) => finish(false, msg),
  };
}

/** A Result for `track`: the analysis outcome. */
export type Outcome<T> = { ok: true; value: T } | { ok: false; error: string };

const isThenable = (v: unknown): v is PromiseLike<unknown> =>
  v !== null && typeof v === "object" && typeof (v as { then?: unknown }).then === "function";

/**
 * Runs `work` (sync or async), then finishes the sink: `finish` turns the success value into the `succeed` texts, `failText`
 * is shown for an error outcome; an exception finishes with `failText: message` and is raised again. The cursor is always
 * restored.
 */
export function track<T>(
  sink: Sink,
  finish: (value: T) => [string, string | undefined],
  failText: string,
  work: () => Promise<Outcome<T>>,
): Promise<Outcome<T>>;
export function track<T>(
  sink: Sink,
  finish: (value: T) => [string, string | undefined],
  failText: string,
  work: () => Outcome<T>,
): Outcome<T>;
export function track<T>(
  sink: Sink,
  finish: (value: T) => [string, string | undefined],
  failText: string,
  work: () => Outcome<T> | Promise<Outcome<T>>,
): Outcome<T> | Promise<Outcome<T>> {
  const settle = (result: Outcome<T>) => {
    if (result.ok) {
      const [tty, plain] = finish(result.value);
      sink.succeed(tty, plain);
    } else sink.fail(failText);
    return result;
  };
  const crash = (e: unknown): never => {
    sink.fail(failText + ": " + (e instanceof Error ? e.message : String(e)));
    throw e;
  };
  let r: Outcome<T> | Promise<Outcome<T>>;
  try {
    r = work();
  } catch (e) {
    return crash(e);
  }
  if (isThenable(r)) return (r as Promise<Outcome<T>>).then(settle, crash);
  try {
    return settle(r);
  } catch (e) {
    return crash(e);
  }
}

/** What a busy sink needs from its surroundings: a terminal, a ticker, a guard and TERM. Tests inject fakes. */
export interface BusyDeps {
  terminal: Terminal;
  ticker: Ticker;
  guard: Guard;
  term: string | undefined;
}

/** The real surroundings: stderr, 80 ms frames, cursor restored on Ctrl-C and exit. */
export const realDeps = (): BusyDeps => ({
  terminal: stderrTerminal(process.env, process.stderr),
  ticker: every(80),
  guard: interruptGuard,
  term: process.env.TERM,
});

/** Makes the sink for one piece of work: `plainStart` is the line printed off a terminal when it begins, `label` the first label. */
export type Busy = (plainStart: string | undefined, label: string) => Sink;

/** A `Busy` over the given surroundings (the real ones by default, taken when the sink is made). */
export const busyOn =
  (deps: () => BusyDeps = realDeps): Busy =>
  (plainStart, label) =>
    createBusy({ ...deps(), plainStart, label });

/** How a cache build reports: given the input labels, returns the sink for it. */
export type Start = (labels: string[]) => Sink;

/** The cache build as the explore verbs and `site` show it: a spinner on a terminal, otherwise `Building cache for X ...` on stderr. */
export const onBusy =
  (busy: Busy = busyOn()): Start =>
  (labels) => {
    const line = Status.buildingLine(ofArray(labels));
    return busy(line, line);
  };

/** No spinner: progress and warnings go to `say` as plain lines (the rebuild-on-request path, tests). */
export const saying =
  (say: (line: string) => void): Start =>
  (labels) => {
    say(Status.buildingLine(ofArray(labels)));
    return {
      phase: () => {},
      warn: say,
      succeed: (_tty, plain) => {
        if (plain !== undefined) say(plain);
      },
      fail: () => {},
    };
  };
