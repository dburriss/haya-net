// `haya site serve` over real HTTP: `serveSite` on a free port (port 0) against a cache built from a describe file in a temp
// directory, answered by fetch. Mirrors tests/Haya.Core.Tests/SiteServeTests.fs.
import { afterAll, describe, expect, test } from "bun:test";
import { mkdtempSync, rmSync, utimesSync, writeFileSync } from "node:fs";
import { connect } from "node:net";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { serveSite } from "./commands.ts";

const root = mkdtempSync(join(tmpdir(), "haya-serve-test-"));
afterAll(() => rmSync(root, { recursive: true, force: true }));

const describeJson = (appName: string) =>
  JSON.stringify({
    apps: [
      {
        collaborators: [],
        meta: { appName, description: "Handles orders", system: "Ordering", repository: "org/ordering", owner: "Ordering Team" },
        responsibilities: [{ description: "Place an order", componentName: "OrderController", componentSource: "src/orders.ts" }],
      },
    ],
    version: "0.1",
  });

let counter = 0;
/** Starts the server on a fresh describe file, runs `body`, and always stops it. */
const withServer = async (cors: boolean, body: (s: { url: string; input: string; stop: () => void }) => Promise<void>) => {
  const dir = join(root, `s${counter++}`);
  Bun.spawnSync(["mkdir", "-p", dir]);
  const input = join(dir, "system.json");
  writeFileSync(input, describeJson("Api"));
  const handle = await serveSite({ cwd: dir, cache: join(dir, "cache"), inputs: [input], refresh: false, host: "127.0.0.1", port: 0, cors });
  expect(handle.err).toBe("");
  expect(handle.code).toBe(0);
  try {
    await body({ url: handle.url.replace(/\/$/, ""), input, stop: handle.stop });
  } finally {
    handle.stop();
  }
};

const waitFor = async (what: string, probe: () => Promise<boolean>) => {
  const deadline = Date.now() + 15_000;
  while (Date.now() < deadline) {
    if (await probe()) return;
    await Bun.sleep(300);
  }
  throw new Error(`timed out waiting for ${what}`);
};

const future = (seconds: number) => new Date(Date.now() + seconds * 1000);
const corsHeaders = (r: Response) => [...r.headers.keys()].filter((k) => k.startsWith("access-control-"));
/** A request line written to the socket as is, so nothing normalises the path. Resolves to the status code. */
const raw = (url: string, target: string) =>
  new Promise<number>((resolve, reject) => {
    const u = new URL(url);
    const sock = connect(Number(u.port), u.hostname, () => sock.write(`GET ${target} HTTP/1.1\r\nHost: ${u.host}\r\nConnection: close\r\n\r\n`));
    let data = "";
    sock.on("data", (d) => (data += d.toString()));
    sock.on("close", () => resolve(Number(data.split(" ")[1])));
    sock.on("error", reject);
  });

describe("site serve over http", () => {
  test("the same url answers html or json by Accept, extension or format", async () => {
    await withServer(false, async ({ url }) => {
      const page = `${url}/apps/ordering/api`;
      const html = await fetch(page);
      expect(html.status).toBe(200);
      expect(html.headers.get("content-type")).toBe("text/html; charset=utf-8");
      expect(html.headers.get("vary")).toBe("Accept");
      expect((await html.text()).toLowerCase()).toContain("<html");
      const byAccept = await fetch(page, { headers: { Accept: "application/json" } });
      expect(byAccept.headers.get("content-type")).toBe("application/json; charset=utf-8");
      expect(byAccept.headers.get("vary")).toBe("Accept");
      const json = await byAccept.text();
      expect(json).toContain('"Api"');
      const byExt = await fetch(`${page}.json`);
      expect(byExt.status).toBe(200);
      expect(await byExt.text()).toBe(json);
      const byFormat = await fetch(`${page}?format=json`);
      expect(byFormat.headers.get("content-type")).toBe("application/json; charset=utf-8");
      expect(await byFormat.text()).toBe(json);
      const root = await fetch(`${url}/`, { headers: { Accept: "application/json" } });
      expect(root.headers.get("content-type")).toBe("application/json; charset=utf-8");
    });
  });

  test("unknown path is 404, unacceptable type is 406, other methods are 405 with Allow", async () => {
    await withServer(false, async ({ url }) => {
      expect((await fetch(`${url}/nope`)).status).toBe(404);
      expect((await fetch(`${url}/`, { headers: { Accept: "image/png" } })).status).toBe(406);
      const post = await fetch(`${url}/`, { method: "POST", body: "x=1" });
      expect(post.status).toBe(405);
      expect(post.headers.get("allow")).toBe("GET, HEAD");
      expect((await fetch(`${url}/`, { method: "PUT", body: "x=1" })).status).toBe(405);
    });
  });

  test("HEAD has the GET headers and length but no body", async () => {
    await withServer(false, async ({ url }) => {
      const page = `${url}/apps/ordering/api`;
      const get = await fetch(page);
      const body = await get.text();
      const head = await fetch(page, { method: "HEAD" });
      expect(head.status).toBe(200);
      expect(await head.text()).toBe("");
      expect(head.headers.get("content-length")).toBe(String(new TextEncoder().encode(body).length));
      expect(head.headers.get("content-length")).toBe(get.headers.get("content-length"));
      expect(head.headers.get("content-type")).toBe(get.headers.get("content-type"));
    });
  });

  test("the four assets are served with their content types", async () => {
    await withServer(false, async ({ url }) => {
      const types: [string, string][] = [
        ["style.css", "text/css; charset=utf-8"],
        ["app.js", "text/javascript; charset=utf-8"],
        ["search.js", "text/javascript; charset=utf-8"],
        ["search.json", "application/json; charset=utf-8"],
      ];
      for (const [name, type] of types) {
        const r = await fetch(`${url}/assets/${name}`);
        expect(r.status).toBe(200);
        expect(r.headers.get("content-type")).toBe(type);
        expect((await r.text()).length).toBeGreaterThan(0);
      }
      expect((await fetch(`${url}/assets/nope.css`)).status).toBe(404);
    });
  });

  test("without --cors there are no CORS headers and OPTIONS is 405", async () => {
    await withServer(false, async ({ url }) => {
      const r = await fetch(`${url}/`);
      expect(r.status).toBe(200);
      expect(corsHeaders(r)).toEqual([]);
      const o = await fetch(`${url}/`, { method: "OPTIONS" });
      expect(o.status).toBe(405);
      expect(corsHeaders(o)).toEqual([]);
    });
  });

  test("with --cors responses carry the origin header and OPTIONS is a preflight", async () => {
    await withServer(true, async ({ url }) => {
      expect((await fetch(`${url}/`)).headers.get("access-control-allow-origin")).toBe("*");
      const o = await fetch(`${url}/`, { method: "OPTIONS" });
      expect(o.status).toBe(204);
      expect(o.headers.get("access-control-allow-origin")).toBe("*");
      expect(o.headers.get("access-control-allow-methods")).toBe("GET, HEAD, OPTIONS");
      expect(o.headers.get("access-control-allow-headers")).toBe("Accept");
    });
  });

  test("traversal-looking paths find nothing", async () => {
    await withServer(false, async ({ url }) => {
      // Bun normalises dot segments before the handler sees them, so only the encoded forms stay distinct
      for (const target of ["/assets/%2e%2e/style.css", "/%2e%2e/%2e%2e/etc/passwd", "/assets/..%2fstyle.css", "/assets/../x", "/../../etc/passwd"]) {
        const status = await raw(url, target);
        expect([400, 404], `${target} gave ${status}`).toContain(status);
      }
    });
  });

  test("an edited source is rebuilt and served, then stop() ends the server", async () => {
    await withServer(false, async ({ url, input, stop }) => {
      expect((await fetch(`${url}/apps/ordering/api`)).status).toBe(200);
      writeFileSync(input, describeJson("Gateway"));
      utimesSync(input, future(5), future(5));
      await waitFor("the rebuilt site", async () => (await fetch(`${url}/apps/ordering/gateway`)).status === 200);
      expect((await fetch(`${url}/apps/ordering/api`)).status).toBe(404);
      stop();
      let refused = false;
      try {
        await fetch(`${url}/`);
      } catch {
        refused = true;
      }
      expect(refused).toBe(true);
    });
  });

  test("a failed rebuild keeps the old site and a later fix is picked up", async () => {
    await withServer(false, async ({ url, input }) => {
      writeFileSync(input, "{ not json");
      utimesSync(input, future(5), future(5));
      // past the 2 s throttle, so a request runs the failing rebuild; the old site still answers, every time
      await Bun.sleep(2500);
      for (let i = 0; i < 3; i++) {
        const r = await fetch(`${url}/apps/ordering/api`);
        expect(r.status).toBe(200);
        expect(await r.text()).toContain("Api");
        await Bun.sleep(700);
      }
      writeFileSync(input, describeJson("Recovered"));
      utimesSync(input, future(10), future(10));
      await waitFor("the fixed site", async () => (await fetch(`${url}/apps/ordering/recovered`)).status === 200);
    });
  });
});
