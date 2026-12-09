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
- **Capabilities**: every responsibility of every app, once per distinct text, with the apps that provide it and the components that carry it; filter the table as you type, and the nav search finds capabilities too.
- **Explorer**: the same page as `haya diagram -f html -d components`, under the site's nav bar and search.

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

## Read the data instead

Next to every `index.html` is an `index.json` with the same page as data, for scripts and tools. See the
[site reference](../reference/site.md#json).
