// `haya site serve` for the TypeScript CLI: the counterpart of `SiteCommand.serveUntil` in src/Haya.Tool/Commands/Site.fs.
// The request handling is `Serve.respond` in Haya.Core; this file is the Bun.serve wiring and the throttled, single-flight
// staleness check that rebuilds the cache and swaps the site while serving.
import type { ViewerSettings } from "../fable_output/Haya.Core/Types.ts";
import * as Serve from "../fable_output/Haya.Core/Serve.ts";
import * as Cache from "./cache.ts";
import { fallbackNotice } from "../fable_output/Haya.Core/Site.ts";
import { value } from "../fable_output/fable_modules/fable-library-ts.5.27.0/Option.ts";

/** How often a request may trigger the staleness check (a stat walk over the source tree). */
export const checkIntervalMs = 2000;

export interface ServeSource {
  viewer: ViewerSettings;
  store: Cache.Store;
  /** Rebuilds the cache from its inputs (what `--refresh` does). */
  rebuild: () => Cache.Result<Cache.Store> | Promise<Cache.Result<Cache.Store>>;
  host: string;
  port: number;
  cors: boolean;
  say: (line: string) => void;
}

export interface Serving {
  url: string;
  port: number;
  /** Stops listening and closes open connections. */
  stop(): void;
}

const seconds = (ms: number) => (Math.round((ms / 1000) * 10) / 10).toString();

const withBrackets = (host: string) => (host.includes(":") && !host.startsWith("[") ? `[${host}]` : host);

/** Starts listening; throws an Error whose message is what to print (`could not listen on ...`). */
export const listen = (src: ServeSource): Serving => {
  const options = new Serve.Options(src.cors);
  const first = Serve.prepare(src.viewer, src.store.persisted, src.store.index);
  if (first.tag === 1) throw new Error(first.fields[0]);
  // the site being served; swapped whole, so a request reads a store and snapshot that belong together
  let current = { store: src.store, snapshot: first.fields[0] };
  const notice = fallbackNotice(src.store.persisted);
  if (notice !== undefined) src.say(`Note: ${value(notice)}`);
  let lastCheck = performance.now();
  let inflight: Promise<void> | undefined;
  // the change a failed rebuild was for: not retried until a newer or different file shows up
  let failed: { shown: string; time: number } | undefined;

  const check = async () => {
    try {
      const change = Cache.newestChange(current.store.persisted);
      if (!change) return;
      if (failed && failed.shown === change.shown && failed.time === change.time) return;
      src.say(`Rebuilding: cache is older than ${change.shown}`);
      const started = performance.now();
      let next: { store: Cache.Store; snapshot: Serve.Snapshot } | string;
      try {
        const rebuilt = await src.rebuild();
        if (!rebuilt.ok) next = rebuilt.error;
        else {
          const snap = Serve.prepare(src.viewer, rebuilt.value.persisted, rebuilt.value.index);
          next = snap.tag === 1 ? snap.fields[0] : { store: rebuilt.value, snapshot: snap.fields[0] };
        }
      } catch (e) {
        next = e instanceof Error ? e.message : String(e);
      }
      if (typeof next === "string") {
        failed = change;
        src.say(`Error: rebuild failed, still serving the previous site: ${next}`);
      } else {
        current = next;
        failed = undefined;
        src.say(`Rebuilt in ${seconds(performance.now() - started)} s`);
      }
    } catch (e) {
      src.say(`Error: staleness check failed: ${e instanceof Error ? e.message : String(e)}`);
    }
  };

  // At most one check or rebuild runs at a time; a request that finds one running waits for it, and the 2 s throttle is
  // measured from the end of the last one so a burst cannot start two.
  const ensureFresh = (): Promise<void> | undefined => {
    if (inflight) return inflight;
    if (performance.now() - lastCheck < checkIntervalMs) return undefined;
    inflight = check().finally(() => {
      lastCheck = performance.now();
      inflight = undefined;
    });
    return inflight;
  };

  const encoder = new TextEncoder();
  const handle = async (req: Request): Promise<Response> => {
    try {
      const pending = ensureFresh();
      if (pending) await pending;
      const { snapshot } = current;
      const url = new URL(req.url);
      const target = url.pathname + url.search;
      const accept = req.headers.get("accept") ?? "";
      const r = Serve.respond(options, snapshot, req.method, target, accept);
      const isHead = req.method.toUpperCase() === "HEAD";
      // Core leaves Content-Length to us; for HEAD it is the length of the GET body
      const body = isHead ? Serve.respond(options, snapshot, "GET", target, accept).Body : r.Body;
      const bytes = encoder.encode(body);
      const headers = new Headers();
      for (const [k, v] of Array.from(r.Headers)) headers.set(k, v);
      headers.set("Content-Length", String(bytes.length));
      return new Response(isHead || r.Status === 204 || r.Status === 304 ? null : bytes, { status: r.Status, headers });
    } catch (e) {
      src.say(`Error: request failed: ${e instanceof Error ? (e.stack ?? e.message) : String(e)}`);
      return new Response("Internal server error\n", { status: 500, headers: { "Content-Type": "text/plain; charset=utf-8" } });
    }
  };

  let server: ReturnType<typeof Bun.serve>;
  try {
    server = Bun.serve({ hostname: src.host, port: src.port, fetch: handle });
  } catch (e) {
    throw new Error(listenMessage(src.host, src.port, e));
  }
  const port = server.port ?? src.port;
  return { url: `http://${withBrackets(src.host)}:${port}/`, port, stop: () => void server.stop(true) };
};

/** The message for a bind failure: `could not listen on 127.0.0.1:8080: Address already in use (try --port)`. */
export const listenMessage = (host: string, port: number, e: unknown): string => {
  const code = (e as { code?: string } | undefined)?.code;
  const reason = code === "EADDRINUSE" ? "Address already in use" : e instanceof Error ? e.message : String(e);
  return `could not listen on ${host}:${port}: ${reason} (try --port)`;
};
