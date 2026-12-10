import { describe, expect, test } from "bun:test";
import * as Status from "./fable_output/Haya.Core/Status.ts";
import { createBusy, stderrTerminal, track, type Guard, type Terminal, type Ticker } from "./status.ts";

const clear = Status.clearLine;
const hide = Status.hideCursor;
const show = Status.showCursor;
const frame = (text: string, n: number, width = 60) => Status.frameLine(width, Array.from(Status.frames(true))[n], text);

function fake(isTty: boolean, colour = false) {
  const log: string[] = [];
  const terminal: Terminal = { write: (s) => void log.push(s), width: () => 60, isTty, supportsColour: colour, unicode: true };
  let tick: () => void = () => {};
  let restore: () => void = () => {};
  const m = {
    tickerStopped: false,
    guardDisposed: false,
    tick: () => tick(),
    restore: () => restore(),
  };
  const ticker: Ticker = (cb) => {
    tick = cb;
    return { stop: () => void (m.tickerStopped = true) };
  };
  const guard: Guard = (r) => {
    restore = r;
    return { dispose: () => void (m.guardDisposed = true) };
  };
  const busy = (o: { term?: string; plainStart?: string; label?: string } = {}) =>
    createBusy({ terminal, ticker, guard, term: o.term, plainStart: o.plainStart, label: o.label ?? "Working" });
  return { terminal, log, m, busy };
}

describe("createBusy on a terminal", () => {
  test("hide, frames, a phase change and a final line that restores the cursor", () => {
    const { log, m, busy } = fake(true);
    const sink = busy({ term: "xterm", plainStart: "ignored", label: "Building cache for Example.sln ..." });
    expect(log).toEqual([hide, frame("Building cache for Example.sln ...", 0)]);
    m.tick();
    sink.phase(Status.openingLabel("Example.sln"));
    m.tick();
    sink.phase(Status.analysingLabel("Example"));
    m.tick();
    sink.succeed("Cached 28 entities in 1.4 s", "ignored");
    expect(log).toEqual([
      hide,
      frame("Building cache for Example.sln ...", 0),
      frame("Building cache for Example.sln ...", 1),
      frame("Opening Example.sln", 2),
      frame("Analysing Example", 3),
      clear + "✔ Cached 28 entities in 1.4 s" + "\n" + show,
    ]);
    expect(m.tickerStopped).toBe(true);
    expect(m.guardDisposed).toBe(true);
  });

  // The same bytes BusyTests.fs pins for the .NET shell ("the exact bytes ...").
  test("parity: the exact bytes equal the golden string BusyTests.fs asserts", () => {
    const { log, m, busy } = fake(true);
    const sink = busy({ label: "Building cache for Example.sln ..." });
    m.tick();
    sink.phase("Opening Example.sln");
    m.tick();
    sink.phase("Analysing Example");
    m.tick();
    sink.succeed("Cached 28 entities in 1.4 s");
    expect(log.join("")).toBe(
      "\u001b[?25l" +
        "\r\u001b[2K⠋ Building cache for Example.sln ..." +
        "\r\u001b[2K⠙ Building cache for Example.sln ..." +
        "\r\u001b[2K⠹ Opening Example.sln" +
        "\r\u001b[2K⠸ Analysing Example" +
        "\r\u001b[2K✔ Cached 28 entities in 1.4 s\n" +
        "\u001b[?25h",
    );
  });

  test("a warning clears the spinner line and is printed above the next frame", () => {
    const { log, m, busy } = fake(true);
    const sink = busy();
    sink.warn("Warning: something");
    m.tick();
    expect(log).toEqual([hide, frame("Working", 0), clear + "Warning: something\n", frame("Working", 1)]);
  });

  test("a failure ends with the cross and the cursor back", () => {
    const { log, busy } = fake(true);
    busy().fail("Analysing X failed");
    expect(log[log.length - 1]).toBe(clear + "✘ Analysing X failed\n" + show);
  });

  test("colour paints the symbol green and red", () => {
    const a = fake(true, true);
    a.busy().succeed("ok");
    expect(a.log[a.log.length - 1]).toBe(clear + "\u001b[32m✔\u001b[0m ok\n" + show);
    const b = fake(true, true);
    b.busy().fail("bad");
    expect(b.log[b.log.length - 1]).toBe(clear + "\u001b[31m✘\u001b[0m bad\n" + show);
  });

  test("finishing twice counts once and ticks after the end draw nothing", () => {
    const { log, m, busy } = fake(true);
    const sink = busy();
    sink.succeed("one");
    const n = log.length;
    sink.fail("two");
    m.tick();
    expect(log.length).toBe(n);
  });

  test("Ctrl-C writes show cursor, and not again after it finished", () => {
    const { log, m, busy } = fake(true);
    const sink = busy();
    m.restore();
    expect(log[log.length - 1]).toBe(show);
    const before = log.length;
    sink.succeed("done");
    m.restore();
    // the final line carries one show-cursor; the guard after finishing adds none
    expect(log.length).toBe(before + 1);
  });
});

describe("createBusy off a terminal", () => {
  test("only plain lines, with no escape bytes", () => {
    const { log, m, busy } = fake(false);
    const sink = busy({ term: "xterm", plainStart: "Building cache for Example.sln ..." });
    sink.phase("Opening Example.sln");
    sink.warn("Warning: w");
    sink.succeed("tty text", "Cached 28 entities in 1.4 s");
    sink.fail("ignored");
    expect(log.join("")).toBe("Building cache for Example.sln ...\nWarning: w\nCached 28 entities in 1.4 s\n");
    expect(log.join("")).not.toContain("\u001b");
    expect(m.tickerStopped).toBe(false);
  });

  test("with no start or end line nothing is written", () => {
    const { log, busy } = fake(false);
    const sink = busy();
    sink.phase("x");
    sink.succeed("tty");
    expect(log).toEqual([]);
  });

  test("TERM=dumb on a terminal behaves as off a terminal", () => {
    const { log, busy } = fake(true);
    const sink = busy({ term: "dumb", plainStart: "Building cache for X ..." });
    sink.succeed("tty", "Cached 1 entities in 0 s");
    expect(log.join("")).toBe("Building cache for X ...\nCached 1 entities in 0 s\n");
    expect(log.join("")).not.toContain("\u001b");
  });
});

describe("track", () => {
  test("sync Ok finishes with the success text", () => {
    const { log, busy } = fake(true);
    const r = track(busy(), (n: number) => [`got ${n}`, undefined], "failed", () => ({ ok: true as const, value: 3 }));
    expect(r).toEqual({ ok: true, value: 3 });
    expect(log[log.length - 1]).toBe(clear + "✔ got 3\n" + show);
  });

  test("async Error finishes with the failure text", async () => {
    const { log, busy } = fake(true);
    const r = await track(busy(), (_: number) => ["ok", undefined], "it failed", async () => ({ ok: false as const, error: "boom" }));
    expect(r).toEqual({ ok: false, error: "boom" });
    expect(log[log.length - 1]).toBe(clear + "✘ it failed\n" + show);
  });

  test("a sync exception restores the cursor and is raised again", () => {
    const { log, m, busy } = fake(true);
    expect(() =>
      track(busy(), (_: number) => ["ok", undefined], "failed", (): never => {
        throw new Error("kaboom");
      }),
    ).toThrow("kaboom");
    expect(log[log.length - 1]).toBe(clear + "✘ failed: kaboom\n" + show);
    expect(m.tickerStopped).toBe(true);
  });

  test("an async rejection restores the cursor and is raised again", async () => {
    const { log, busy } = fake(true);
    const p = track(busy(), (_: number) => ["ok", undefined], "failed", async (): Promise<never> => {
      throw new Error("kaboom");
    });
    await expect(p).rejects.toThrow("kaboom");
    expect(log[log.length - 1]).toBe(clear + "✘ failed: kaboom\n" + show);
  });

  test("off a terminal the plain text is printed on success", () => {
    const { log, busy } = fake(false);
    track(busy({ plainStart: "start" }), (_: number) => ["tty", "plain"], "failed", () => ({ ok: true as const, value: 1 }));
    expect(log.join("")).toBe("start\nplain\n");
  });
});

describe("stderrTerminal", () => {
  const stream = (isTTY: boolean | undefined, columns?: number) => ({ isTTY, columns, write: () => true });
  const utf8 = { LANG: "en_US.UTF-8", TERM: "xterm-256color" };

  test("a tty gets colour, unicode and its columns", () => {
    const t = stderrTerminal(utf8, stream(true, 100));
    expect(t.isTty).toBe(true);
    expect(t.supportsColour).toBe(true);
    expect(t.unicode).toBe(true);
    expect(t.width()).toBe(100);
  });
  test("not a tty: no colour, width falls back to 80", () => {
    for (const isTTY of [false, undefined]) {
      const t = stderrTerminal(utf8, stream(isTTY));
      expect(t.isTty).toBe(false);
      expect(t.supportsColour).toBe(false);
      expect(t.width()).toBe(80);
    }
  });
  test("NO_COLOR non-empty turns colour off, empty does not", () => {
    expect(stderrTerminal({ ...utf8, NO_COLOR: "1" }, stream(true)).supportsColour).toBe(false);
    expect(stderrTerminal({ ...utf8, NO_COLOR: "" }, stream(true)).supportsColour).toBe(true);
  });
  test("TERM=dumb: no colour, ascii, and Status.animates is false", () => {
    const t = stderrTerminal({ TERM: "dumb" }, stream(true));
    expect(t.supportsColour).toBe(false);
    expect(t.unicode).toBe(false);
    expect(Status.animates(t.isTty, "dumb")).toBe(false);
    expect(Status.animates(t.isTty, "xterm")).toBe(true);
  });
  test("noColor option turns colour off but keeps the tty", () => {
    const t = stderrTerminal(utf8, stream(true), { noColor: true });
    expect(t.supportsColour).toBe(false);
    expect(t.isTty).toBe(true);
  });
  test("a non-UTF-8 locale gives ascii", () => {
    expect(stderrTerminal({ LANG: "en_US.ISO-8859-1", TERM: "xterm" }, stream(true)).unicode).toBe(false);
  });
  test("write goes to the stream", () => {
    const out: string[] = [];
    stderrTerminal(utf8, { isTTY: true, write: (s) => out.push(s) }).write("x");
    expect(out).toEqual(["x"]);
  });
});
