<p align="center">
  <img src="docs/images/haya-logo.svg" alt="haya" width="280">
</p>

<h3 align="center">Living architecture docs, generated from your code.</h3>

<p align="center">
  Haya reads small annotations you put next to your code (<code>Responsibility</code>, <code>Important</code>, <code>Collaborator</code>, <code>App</code>)
  and generates CRC documents, C4 diagrams, a Backstage catalog and Datadog Software Catalog entities, for <b>C#</b> and <b>TypeScript</b> codebases.
</p>

<p align="center">
  <a href="https://github.com/dburriss/haya-net/actions/workflows/build.yml"><img src="https://github.com/dburriss/haya-net/actions/workflows/build.yml/badge.svg" alt="Build and test"></a>
  <a href="https://www.nuget.org/packages/Haya.Tool"><img src="https://img.shields.io/nuget/v/Haya.Tool?logo=nuget&label=Haya.Tool" alt="NuGet Haya.Tool"></a>
  <a href="https://www.nuget.org/packages/Haya"><img src="https://img.shields.io/nuget/v/Haya?logo=nuget&label=Haya" alt="NuGet Haya"></a>
  <a href="https://github.com/dburriss/haya-net/blob/main/LICENSE"><img src="https://img.shields.io/github/license/dburriss/haya-net" alt="License"></a>
</p>

## Goals

Documentation goes stale in proportion to how far it sits from the code it describes. A code comment is easier to keep
current than a Markdown file in the repo, and that is easier than a page in an external wiki. Haya is built on that:

- **Put the meaning in the code.** Say what a class is for, and who it works with, right next to it, as an annotation.
- **Generate the docs.** CRC documents, diagrams and catalogs come from those annotations, so they change when the code does.
- **Highlight what matters.** Responsibilities and collaborators, not every type and method.
- **Give threads to pull.** Every entry links back to source that is always up to date, so a reader can follow it into the code.
- **Make it visual and explorable.** Diagrams and an interactive explorer, so you can find your own way around.
- **Give agents a queryable view.** A structured, queryable view of the system architecture (the explore commands and MCP tools), so an agent can ask who uses what, who owns it and what breaks, instead of reading the code.
- **Compose across repositories.** Each codebase describes itself, and those descriptions merge into one picture, so hundreds of applications across hundreds of repositories can be tied together.

## What it does

- **CRC documents.** Components, Responsibilities and Collaborators as Markdown, with a "Noteworthy components" table for classes marked `[Important]`, optionally with embedded diagrams. See the [CLI reference](docs/reference/cli.md).
- **C4 diagrams.** Level 1 (system context) and level 2 (containers) as Mermaid. See [Generate C4 diagrams](docs/how-to/generate-diagrams.md).
- **Interactive explorer.** `diagram -f html` writes one self-contained page that starts with every system collapsed and lets you open systems, follow relationships, search and filter, for systems too big for a static diagram. See [Explore the system graph](docs/how-to/explore-the-system-graph.md), or try the [live example site](https://dburriss.github.io/haya-net/), built in CI from [examples/org-explorer](examples/org-explorer) (the explorer is one of its pages).
- **Backstage catalog.** One component per application with dependencies. See [Publish to Backstage](docs/how-to/publish-to-backstage.md).
- **Datadog Software Catalog.** `entity.datadog.yaml` with services, datastores, queues, systems and their dependencies. See [Publish to Datadog](docs/how-to/publish-to-datadog.md).
- **LikeC4 model.** `haya likec4` writes systems, apps, users and relationships as LikeC4 DSL (`.c4`), as one file or split. See [Export to LikeC4](docs/how-to/export-to-likec4.md).
- **Static site.** `haya site generate` writes a browsable site of owners, systems and apps, with the explorer, from the cache. `haya site serve` serves it over http, as html or json. See the [CLI reference](docs/reference/cli.md#site-generate).
- **Coding agents.** `haya mcp` serves the architecture queries (`find`, `show`, `relations`, `impact`) to an AI coding agent such as Claude Code, over MCP, from a cache of the solution. C# only. See [Use Haya with an AI coding agent](docs/how-to/use-haya-with-an-ai-agent.md).
- **Describe files.** A JSON/YAML description of an application that every other command accepts as input. See the [describe format](docs/reference/describe-format.md).
- **Many systems at once.** Merge several codebases, C# and TypeScript mixed, into one picture. See [Document several systems together](docs/how-to/document-multiple-systems.md).
- **Same output on both stacks.** The C# tool (`Haya.Tool`) and the TypeScript tool (`Haya.Bun`) share one rendering core. See [Architecture](docs/explanation/architecture.md).

Haya is not a replacement for good documentation practices. It keeps a minimum level of documentation next to the code,
so it stays current and a new joiner has somewhere to start exploring.

## Get started

Install the tool and the attributes package (alpha, hence `--prerelease`; .NET 10 SDK required):

```bash
dotnet tool install --global Haya.Tool --prerelease
dotnet add package Haya --prerelease
```

For TypeScript, see the [TypeScript tutorial](docs/tutorials/getting-started-typescript.md).

Then annotate your code and run one command. Each attribute says one thing: what the system and app are, who uses the
app, what it does, what it talks to and which class to look at first:

```csharp
// The entry point names the app, the system it belongs to, and who uses it
[System("Ordering", Description = "Takes customer orders and gets them paid", Owner = "Ordering Team")]
[App(Name = "PaymentsApi", System = "Ordering", Kind = AppKind.Api, Technology = ".NET 10 / ASP.NET Core",
    Description = "Handles processing payment for a shopping cart", Owner = "Ordering Team",
    Repository = "org/payment-api", Tier = "1", Lifecycle = "production")]
[User("Customer", Relationship = Relationship.External, Description = "Pays for the items in their cart")]
public class PaymentsApi;

// A use case of the app
[Responsibility(Description = "Handles order processing", Tags = ["pci", "card-payments"])]
public class CreditCardPaymentUsecase(CardGateway gateway) { }

// What the app talks to, and how
[Collaborator(Name = "Visa Payment Provider", System = "VISA", Relationship = Relationship.External,
    Direction = Direction.Downstream, Protocol = "HTTPS", DataDescription = "Process payment",
    Description = "Handles payment processing of Visa cards")]
public class VisaPaymentService { }

// A class worth finding first, with the reason
[Important(Description = "Every card charge goes through here")]
public class CardGateway { }
```

```bash
haya crc -cc ./Example.sln
```

The full annotated file is [`HayaEcomm.cs`](examples/dotnet/Example/HayaEcomm.cs), and every attribute and property is in the [attributes reference](docs/reference/attributes.md).

### Install the agent skill

The `haya-annotate` skill teaches a coding agent (Claude Code, Copilot, Cursor, Codex and others) to annotate a
codebase with Haya and to explore one that already has it. Install it with the GitHub CLI:

```bash
gh skill install dburriss/haya-net haya-annotate --agent claude-code --scope user
```

Or with the [skills](https://github.com/vercel-labs/skills) CLI:

```bash
npx skills add dburriss/haya-net --skill haya-annotate
```

Use `--scope project` to install into the current repository only, and `gh skill update` to pick up new versions.

Start with the tutorial for your stack:

- [Getting started with C#](docs/tutorials/getting-started-csharp.md)
- [Getting started with TypeScript](docs/tutorials/getting-started-typescript.md)
- [Custom C# attributes](docs/tutorials/custom-attributes-csharp.md)
- [Custom TypeScript annotations](docs/tutorials/custom-attributes-typescript.md)

See the annotated [C# example](examples/dotnet/Example/HayaEcomm.cs) and its [generated CRC](examples/dotnet/Example/CRC.md). For several apps in one project, see the [monorepo example](examples/monorepo).

## Documentation

Organised by [Diataxis](https://diataxis.fr/), starting at the [docs](docs/README.md):

| I want to... | Go to |
| --- | --- |
| Learn Haya by doing | [Tutorials](docs/tutorials/getting-started-csharp.md) |
| Get a specific job done | [How-to guides](docs/README.md#how-to-guides-get-a-specific-job-done) |
| Look up a flag or attribute | [CLI](docs/reference/cli.md), [Attributes](docs/reference/attributes.md) |
| Give a coding agent the architecture | [Use Haya with an AI coding agent](docs/how-to/use-haya-with-an-ai-agent.md), [MCP tools](docs/reference/mcp-tools.md) |
| Understand why it works this way | [Concepts](docs/explanation/concepts.md), [ADRs](docs/adr/README.md) |

More: [examples](examples/README.md) · [changelog](CHANGELOG.md) · [contributing](docs/contributing.md)

## License

[MIT](LICENSE)
