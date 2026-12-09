# ADR034: Serving the site: `haya site serve`

Date: 2026-12-09  
Status: Accepted  
Author: dburriss  
Builds on: [ADR033](ADR033-site-generation.md) (the site and `Site.negotiate`)

### Context
ADR033 made the site data first, with one `negotiate` function so a server could answer html for people and json for tools from the same url.
`site serve` is that server. It has to behave the same in the .NET tool and the Bun CLI, stay fresh while someone edits code, and not expose
more than the user expects.

### Decision
- **Serve from memory through shared code.** `Haya.Core.Serve` (Fable-safe, pure) builds a snapshot (routes, every page rendered as html and json, the
  assets) and `respond` maps method, path and `Accept` to status, headers and body. The two shells only translate their http request to `respond` and write the
  result. Only known routes and four assets are served, so there is no path traversal. `GET` and `HEAD` only (405 with `Allow` otherwise).
- **.NET: `HttpListener`, not Kestrel.** Kestrel needs the ASP.NET framework reference, which a console tool does not otherwise carry. `HttpListener` is in the base
  runtime. The trade-off: it is lower level, has no HTTP/2, and adds a `Server` header. **Bun: `Bun.serve`.**
- **Staleness: a throttled check per request, with a single-flight rebuild, not a file watcher.** A request may start the check (`IndexStore.staleNote` on .NET,
  `Cache.staleNote` on Bun) at most once every 2 seconds. When stale, one rebuild runs and the request waits for it, so any request after an edit sees the new
  site; concurrent requests share the rebuild. Watchers are flaky across platforms, noisy (`bin` and `obj` change during every build) and need a recursive watch over
  the source tree; the stat walk the cache already does is cheap. A failed rebuild keeps serving the old site, logs to stderr and is not retried until the newest source
  file (its mtime) changes again, so a broken edit does not rebuild on every request.
- **Requests wait for a rebuild on both stacks.** On .NET they await the shared rebuild task; on Bun the rebuild also blocks the event loop because analysis is synchronous. Either way every request after an edit sees the new site.
- **Localhost by default.** `--host 127.0.0.1`; listening wider is the user's explicit choice (`--host 0.0.0.0`) and is documented as exposing the site.
- **CORS is opt-in.** `--cors` adds `Access-Control-Allow-Origin: *` and answers `OPTIONS` preflight. Without it there are no CORS headers. `*` on a localhost
  server means any web page the user visits while it runs can read the site, which is why it is off by default and the docs warn about it.

### Consequences
- Both stacks answer with the same status, content type and body (`bun run parity`); the differences that remain are shell artefacts (`Date` and `Server`
  headers, 411 for a bodyless `POST` on .NET, dot-segment normalisation on Bun) and are listed in the site reference.
- No HTTP/2 or TLS on .NET; put a reverse proxy in front for anything beyond local use.
- A source change shows up on the next request after at most 2 seconds, at the cost of that request waiting for the rebuild.
