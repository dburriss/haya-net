# Haya documentation

Pick the page that matches what you are doing right now.

## Tutorials: learn by doing

- [Getting started with C#](tutorials/getting-started-csharp.md): annotate a .NET project and generate your first CRC document.
- [Getting started with TypeScript](tutorials/getting-started-typescript.md): the same for a TypeScript project.
- [Custom C# attributes](tutorials/custom-attributes-csharp.md): create your own attributes with values baked in.
- [Custom TypeScript annotations](tutorials/custom-attributes-typescript.md): the same for a TypeScript project.

## How-to guides: get a specific job done

- [Generate C4 diagrams](how-to/generate-diagrams.md)
- [Explore the system graph](how-to/explore-the-system-graph.md): an interactive page for systems too big for a diagram
- [Find out who is affected](how-to/explore-architecture.md): ask the terminal what breaks, what calls what
- [Use Haya with an AI coding agent](how-to/use-haya-with-an-ai-agent.md): register `haya mcp` in Claude Code, and keep its cache current
- [Generate a site](how-to/generate-a-site.md): browse owners, systems and apps as static pages, with the explorer
- [Publish to a Backstage catalog](how-to/publish-to-backstage.md)
- [Publish to the Datadog Software Catalog](how-to/publish-to-datadog.md)
- [Export to LikeC4](how-to/export-to-likec4.md): a `.c4` model of systems, apps and relationships
- [Document several systems together](how-to/document-multiple-systems.md)
- [Document several apps in one project](how-to/document-several-apps-in-one-project.md): a monorepo, one `App` per entry point
- [Include attributes from referenced packages](how-to/include-referenced-packages.md)
- [Enable shell completion](how-to/enable-shell-completion.md): Tab for commands and the names of apps, systems and owners
- [Configure Haya](how-to/configure-haya.md): keep flags in `.haya/config.json`
- [Run Haya in CI](how-to/run-in-ci.md)
- [Troubleshoot errors](how-to/troubleshoot.md)

## Reference: look something up

- [CLI](reference/cli.md): commands, flags and defaults for `haya` (C#) and the TypeScript CLI.
- [Query commands](reference/cli-query.md): `system`, `app`, `owner`, `type`, `find`, `cache` and `completions`.
- [MCP tools](reference/mcp-tools.md): `find`, `show`, `relations` and `impact` for coding agents, served by `haya mcp` (C# only).
- [Site](reference/site.md): the layout and json of `haya site generate`, and the responses of `haya site serve`.
- [Configuration](reference/configuration.md): settings, files, environment variables and `haya config`.
- [Attributes and annotations](reference/attributes.md): `App`, `Responsibility`, `Important`, `Collaborator`, `User` and their enums.
- [Describe file format](reference/describe-format.md)
- [Graph format](reference/graph-format.md): the data embedded in the interactive html diagram.

## Explanation: understand the why

- [Concepts](explanation/concepts.md): CRC, systems, applications and how they map to diagrams.
- [Architecture](explanation/architecture.md): how the C# and TypeScript tools share one core.
- [Complexity colours](explanation/complexity-colours.md): what the colours in the interactive explorer mean, and what they do not.
- [Architecture decision records](adr/README.md)

## Contributing

- [Contributing](contributing.md): build, test and parity checks.

Also see the [examples](../examples/README.md) and the [changelog](../CHANGELOG.md).
