---
name: haya-annotate
description: Annotate a C# or TypeScript codebase with Haya attributes (App/Responsibility/Important/Collaborator/User), and explore the architecture of a codebase that already has them (CRC, C4 diagrams, html explorer, Backstage, Datadog, LikeC4, `haya` CLI and `haya mcp` tools). Use whenever the user mentions Haya, the `haya` CLI or its MCP tools, CRC cards or CRC.md, documenting or mapping a codebase's architecture from attributes, a C4 or system-context diagram generated from code, or asks to "add Haya", "annotate this repo", "who uses X", "what does X depend on", "who owns X", "what is the blast radius of X" or "what breaks if X goes down" in a project that uses Haya, even if they do not say "skill".
---

# Annotate and explore a codebase with Haya

Haya turns a few attributes placed in code into living architecture docs. You annotate the code; `haya` reads it
(Roslyn for C#, the TypeScript compiler for TS) and renders CRC markdown, Mermaid C4 diagrams, an html explorer,
Backstage and Datadog entities, and a LikeC4 model with a sequence view per capability (`haya likec4`). Annotate sparingly: the output is only as good as the few classes you pick.

Two jobs, one tool: **annotate** a codebase (Workflow below), or **ask questions** of one that is already annotated
(Explore, further down). Check which you are in first: a `.haya/` folder, a `CRC.md`, `haya` or `@haya/annotations` in
the project, or `[App(` / `[assembly: App(` / `@App(` in the source mean it is annotated. If the user only wants answers
("who uses X", "what breaks if X is down"), do not annotate: go to Explore. If `haya mcp` tools (`find`, `show`,
`relations`, `impact`) are in your tool list, use them for questions instead of shelling out.

## Concepts

- **System**: apps that work together to provide a service. Apps join one by naming it in `App(System = ...)`.
  **App**: one deployable piece of software, declared once with `App` (the C4 "container" is called an app here).
  **Responsibility**: a use case or capability of an app. **Important**: a class worth finding, with the reason.
  **CRC**: Component (the annotated class), Responsibilities, Collaborators.
- **System attribute** (`[System("Shop", Description = ..., Owner = ..., Repository = ...)]`, TS `@System({ name, ... })` or
  `system({ ... })`): lets the owner of a system say what the system itself is, in its own words: its description, its
  owner and a default repository for its apps. A system has its own description; it is not an app's text borrowed. An app
  that names no `Repository` takes its system's. Declare it once per system you own, on any class or the assembly (the entry
  point of one of its apps is a good home). It is not a component and not tied to an app.
- **Collaborator**: another app, system or broker this app talks to. `Direction` says who calls whom, `Relationship`
  says whether it is inside our organisation (`Internal`, the default, even for another team's system; `External` only for a
  vendor or third party, drawn outside the boundary), `Interaction` marks event links. Another `System` name is not a
  reason to use `External`: see the `Relationship` rule in `references/attributes.md`.
- **User**: whoever uses an app: a person, an AI agent or a mobile app. A user is a collaborator that is always
  `Upstream` and has no app or system of its own, so it takes no `Interaction`. In C4 a person is drawn as a person,
  an agent or mobile app as a system tagged `[AI agent]` / `[Mobile app]`.
- A class belongs to the app of its own project (package), or to the one it names with `App =`.
- Haya only knows what is annotated: every answer is "what is declared", never "what exists".

## Workflow

1. **Survey** the codebase before touching it: solutions/projects (or `package.json`s), entry points, controllers,
   handlers, HTTP/queue clients, who calls the system. Read existing docs first (README, `docs/`, ADRs, OpenAPI
   specs, diagrams): they often name the apps, teams, repos, tiers and relationships. Infer apps from the project
   layout and collaborators from clients, configured URLs and queue names.
   **Never invent facts.** `Owner`, `Repository`, `Tier`, `Lifecycle` and relationships between apps come from the
   code or docs. A made-up team or call in the architecture docs is worse than a blank, so leave it unset and list
   what you could not confirm in your answer. `Description`, `Technology` and `Kind` you can infer from the code,
   the csproj or `package.json`, and should always set.
2. **Prerequisites** (skip if `haya --help` works). C#: `dotnet tool install --global Haya.Tool --prerelease`, then
   `dotnet add package Haya --prerelease` in each project. TypeScript: `@haya/annotations` and the Bun CLI are not
   on npm yet; the TypeScript tutorial below builds them from a clone of the repo.
3. **Annotate** in this order, stopping when the picture is useful: `App` on each entry point, then `System` once per
   system the codebase owns (what the system is for; `Owner`/`Repository` only if the docs name them), then
   `User`/`Collaborator` at the edges, then `Responsibility` on use cases, then `Important` sparingly (never on a class that already has a `Collaborator` or `Responsibility`). Fill every
   property you can source (see step 1). A person, agent or mobile app that calls the system is a `User` (declare
   each once); another app or system is a `Collaborator`. Names and enum values are in `references/attributes.md`:
   use those, never guess. "Sparingly" is about classes: a class shared by several apps still gets one per app.
   Which class gets which attribute matters as much as which attributes: `App` on `Program`/`Startup`, `User` and
   `Collaborator` on the controllers, clients and handlers that do the talking (never on `Startup`), `Responsibility` on the
   class that does the work, often a use case behind a thin controller. See `references/placement-csharp.md`.
   Run the build before `haya`: a wrong enum or property name is an error naming the attribute, property and
   file:line, so read it and fix that line.
4. **Generate and look**: run `haya crc -cc <solution>` first, then open the explorer
   (`haya diagram -f html -d components <solution>`), writing with `-o` to a path outside the repo. Commands:
   `references/cli.md`. The explore commands (`app ls`, `find`, ...) create `.haya/cache/` in the current
   directory; it is derived data, so add it to `.gitignore`, and run `haya cache build` after changing annotations
   or old answers are served (a stale cache prints "cache is older than <file>"; "0 entities" means an empty one). Both CLIs have the explore commands.
   Add `Responsibilities` to every `User` and `Collaborator` to link its call to the flow of a capability: on a trigger (`User`,
   upstream), the app's own responsibilities it starts; on a downstream call, the called app's responsibilities it uses. That
   links triggers and downstream calls into the sequence views in LikeC4 and the diagrams on the capability pages. With no list
   it is not in any flow (see `references/attributes.md`); skip it only if you do not need capability flows.
5. **Read the output critically** and refine: missing apps, misplaced classes and unnamed collaborators show up
   as warnings or gaps. Fix the annotations, regenerate. Finish by telling the user what you could not confirm
   (owners, repos, links you inferred) so they can correct it. Say what an answer rests on: "impact: 0 apps" only
   means no declared app depends on it, not that nothing does.

Run `haya --help` and `haya <command> --help` rather than guessing flags; the tool is alpha and flags change.

## Explore: from question to command

Every query command has an MCP tool of the same name; use the tool when you have it. Say what an answer rests on.

| Question | CLI | MCP tool |
| --- | --- | --- |
| What is in here? | `haya system ls`, `haya app ls`, `haya find <terms>` | `find` (`entity=app`, no terms lists) |
| What is this app/class for? Who owns it? | `haya app show <name>`, `type show`, `owner show` | `show` |
| What does X depend on / who uses X? | `haya app uses X`, `haya app used-by X` | `relations` (`direction`, `depth=2`) |
| Who uses the app (people, agents, mobile apps)? | `haya app used-by X` (rows of kind `user`) | `relations` with `direction=used-by` |
| What breaks if X is down, and whose teams and users? | `haya app impact X --through-events` | `impact` with `throughEvents=true` |
| What does each of many apps depend on (a kind, a system, all)? | `haya app ls --edges` (+ filters), not `app uses` once per app | `find entity=app edges=true` |
| What does nothing depend on / depends on nothing? | `haya app ls --unused` / `--no-uses` | `find entity=app unused=true` / `noUses=true` |
| An external service (Visa, a vendor)? | `haya system impact Visa` (a system, not an app) | `impact` with `entity=system` |

Reading the answers:
- Ask impact **with events** (`--through-events` / `throughEvents`): without it a consumer of a broker is missed. The
  last line gives the counts for both readings.
- "0 apps" / "nothing depends on it" means no declared app depends on it, not that nothing does. Say so.
- `uses` counts include external services known only as a system; `app uses X` shows what they are.
- A name that matches several things is an ambiguity answer (CLI exit code 2): repeat with the full id
  (`app:<system>_<app>`) or the entity.
- Facts the annotations do not hold (owner, tier, repo) are blank, not unknown to the code: say "not declared".
- Check the cache note at the end of an answer; rebuild with `haya cache build` when it says the cache is older.

## CRC is a thread to pull

The CRC document (Component, Responsibilities, Collaborators) is the quickest overview of an unfamiliar system:
every annotated class with what it is for and who it talks to. Read it as a list of leads, not a conclusion. Pick
a responsibility or collaborator, then dig: `haya find <term>`, `haya type show <name>`, `haya app uses <app>`,
and read the code it points to. When a lead is missing, that is a hint to add an annotation.
For "what does nothing depend on" or "what depends on nothing", `haya app ls --unused` and `--no-uses` answer in one call
(each app row also shows `uses`, `used-by` and `users` counts; see `references/cli.md`).
To see what many apps use, add `--edges` to `app ls` (MCP: `find` with `edges=true`): one call lists the names under
each app, where per-app `app uses` / `relations` calls cost one call each.

## C4 and the explorer

C4 is a map at one zoom level. Level 1 (system context) shows systems and people; level 2 (containers, called
apps here) shows the apps inside a system. A map is bounded on purpose: it leaves things out so the rest is
readable, so do not try to make a diagram show everything, and never use it as a class diagram.

The explorer (`-f html`) is not trying to be C4. It is a way to drill down from systems to apps to the important
components and find anything: search, filter by tag, follow dependencies. It shows the components you marked
(responsibilities, collaborators, `Important`), not every class. Use diagrams to communicate, the explorer to
investigate.

## More information

Docs: https://github.com/dburriss/haya-net/tree/main/docs (start at `README.md`).
- Attributes reference: `docs/reference/attributes.md`; concepts: `docs/explanation/concepts.md`
- CLI reference: `docs/reference/cli.md` and `docs/reference/cli-query.md`
- Tutorials: `docs/tutorials/getting-started-csharp.md`, `getting-started-typescript.md`
- How-tos: `docs/how-to/` (multiple systems, several apps in one project, CI, Backstage, Datadog, LikeC4, troubleshooting)
- Decisions: `docs/adr/README.md`
