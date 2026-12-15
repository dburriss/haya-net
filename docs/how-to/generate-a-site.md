# Generate a site of your owners, systems and apps

Write a static site you can open from disk or host anywhere: a page per owner, system and app, with navigation and search,
and the [interactive explorer](explore-the-system-graph.md) as one of its pages. The layout and the json are in the
[site reference](../reference/site.md).

## Generate it

From the folder with your solution (C#) or `tsconfig.json` (TypeScript):

```bash
haya site generate -o site
```

The first run builds the cache (`.haya/cache`), as the [explore commands](explore-architecture.md) do; later runs reuse it and note on
stderr when it is stale. Pass `--refresh` to rebuild it first.

Open `site/index.html` in a browser. It needs no server.

## What is in it

- **Owners**: a table of owners, and per owner a table of its apps with system, tech, kind, tier, lifecycle and repository.
- **Systems**: a list of systems, and per system its apps, owners and what it uses and is used by.
- **Apps**: a CRC view (a table of responsibilities with the components that carry them, and a table of collaborators with their components, tech and description) with the app's tech, owner, repository, tier,
  lifecycle and tags, and a link into the explorer.
- **Capabilities**: every responsibility of every app, once per distinct text, with the apps that provide it and the components that carry it; filter the table as you type, and the nav search finds capabilities too. A capability's page shows a diagram of the callers that reach it and what it calls (it needs a cache with class dependencies, which a build from the solution or from `describe --detail members` has).
- **Explorer**: the same page as `haya diagram -f html -d components`, under the site's nav bar and search.

Each component links to its source file at `<repository>/blob/HEAD/<path>#L<line>`. The repository is the app's `Repository` (a slug is
expanded against `repository.baseUrl`) or `repository.default`; see [Configure Haya](configure-haya.md). The path is relative to the folder you
analysed, so the links are right only when that folder is the repository root. With a default repository this holds for every app, and analysing
a subfolder of a monorepo gives wrong links.

The pages are built from the attributes, so what shows up is what you annotated. Metadata you left out is left blank. An owner is a
name written on an app, so an owner that only appears on an external system has no page of its own.

## Keep the output folder in config

```bash
haya config set site.output docs/site
```

`-o` still wins. Without `site.output`, `output.path` is used with `site` appended (`docs/haya/site`), and without that `./site`.
See [Configure Haya](configure-haya.md).

## Publish it

The folder is plain files, so copy it to any static host or an artifact of your CI job ([Run Haya in CI](run-in-ci.md)). Links are
relative, so it works under any path. Regenerate it when the code changes; there is no incremental mode.

## Serve it locally

To browse the site without writing files, and to get the same pages as json from a script:

```bash
haya site serve
```

It prints `Serving site at http://127.0.0.1:8080/ (Ctrl-C to stop)`; open that URL. The first run builds the cache like `generate`; pass
`--refresh` to rebuild it before serving.

The same URL answers html or json depending on the `Accept` header:

```bash
curl -H 'Accept: application/json' http://127.0.0.1:8080/owners/
curl http://127.0.0.1:8080/owners/index.json     # a .json suffix
curl 'http://127.0.0.1:8080/owners/?format=json' # or ?format=json
```

The suffix and `?format=` beat the header. The rules are in the [site reference](../reference/site.md#content-negotiation).

Change where it listens with `--port` and `--host`:

```bash
haya site serve --port 9000
haya site serve --host 0.0.0.0
```

The default host is `127.0.0.1`, so only your machine can reach it. `--host 0.0.0.0` listens on every network interface and exposes the
site (your owners, systems and apps) to anyone who can reach your machine.

You do not need to restart it after editing the code. On the next request after a source file changes, the cache is rebuilt and the new site
is served (the check runs at most once every 2 seconds, and that request waits for the rebuild). If a rebuild fails, the previous site keeps being
served and the error goes to stderr; it is retried once a source file changes again.

### Reading it from a web page

Browsers stop a page on another origin from reading the server's responses. If you have a local web app that needs to fetch the json,
start the server with `--cors`:

```bash
haya site serve --cors
```

This adds `Access-Control-Allow-Origin: *` and answers preflight requests. Only use it when you need it: while the server runs, any web page
you visit in your browser can read the site. Without `--cors` no CORS headers are sent.

## Read the data instead

Next to every `index.html` is an `index.json` with the same page as data, for scripts and tools. See the
[site reference](../reference/site.md#json).
