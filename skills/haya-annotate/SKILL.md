---
name: haya-annotate
description: Annotate a C# or TypeScript codebase with Haya attributes (App/Responsibility/Important/Collaborator/User), then generate or explore the architecture docs (CRC, C4 diagrams, html explorer, Backstage, Datadog). Use whenever the user mentions Haya, `haya` CLI, CRC cards or CRC.md, documenting or mapping a codebase's architecture from attributes, a C4 or system-context diagram generated from code, or asks to "add Haya", "annotate this repo", "find what depends on X" or "what breaks if X goes down" in a project that uses Haya, even if they do not say "skill".
---

# Annotate a codebase with Haya

Haya turns a few attributes placed in code into living architecture docs. You annotate the code; `haya` reads it
(Roslyn for C#, the TypeScript compiler for TS) and renders CRC markdown, Mermaid C4 diagrams, an html explorer,
Backstage and Datadog entities. Annotate sparingly: the output is only as good as the few classes you pick.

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
3. **Annotate** in this order, stopping when the picture is useful: `App` on each entry point, then
   `User`/`Collaborator` at the edges, then `Responsibility` on use cases, then `Important` sparingly. Fill every
   property you can source (see step 1). A person, agent or mobile app that calls the system is a `User` (declare
   each once); another app or system is a `Collaborator`. Names and enum values are in `references/attributes.md`:
   use those, never guess. "Sparingly" is about classes: a class shared by several apps still gets one per app.
   Run the build before `haya`: a wrong enum or property name is an error naming the attribute, property and
   file:line, so read it and fix that line.
4. **Generate and look**: run `haya crc -cc <solution>` first, then open the explorer
   (`haya diagram -f html -d components <solution>`), writing with `-o` to a path outside the repo. Commands:
   `references/cli.md`. The explore commands (`app ls`, `find`, ...) create `.haya/cache/` in the current
   directory; it is derived data, so add it to `.gitignore`, and run `haya cache build` after changing annotations
   or old answers are served (a stale cache prints "cache is older than <file>"; "0 entities" means an empty one). Both CLIs have the explore commands.
5. **Read the output critically** and refine: missing apps, misplaced classes and unnamed collaborators show up
   as warnings or gaps. Fix the annotations, regenerate. Finish by telling the user what you could not confirm
   (owners, repos, links you inferred) so they can correct it. Say what an answer rests on: "impact: 0 apps" only
   means no declared app depends on it, not that nothing does.

Run `haya --help` and `haya <command> --help` rather than guessing flags; the tool is alpha and flags change.

## CRC is a thread to pull

The CRC document (Component, Responsibilities, Collaborators) is the quickest overview of an unfamiliar system:
every annotated class with what it is for and who it talks to. Read it as a list of leads, not a conclusion. Pick
a responsibility or collaborator, then dig: `haya find <term>`, `haya type show <name>`, `haya app uses <app>`,
and read the code it points to. When a lead is missing, that is a hint to add an annotation.
For "what does nothing depend on" or "what depends on nothing", `haya app ls --unused` and `--no-uses` answer in one call
(each app row also shows `uses`, `used-by` and `users` counts; see `references/cli.md`).

## C4 and the explorer

C4 is a map at one zoom level. Level 1 (system context) shows systems and people; level 2 (containers, called
apps here) shows the apps inside a system. A map is bounded on purpose: it leaves things out so the rest is
readable, so do not try to make a diagram show everything, and never use it as a class diagram.

The explorer (`-f html`) is not trying to be C4. It is a way to drill down from systems to apps to the important
components and find anything: search, filter by tag, follow dependencies. It shows the components you marked
(responsibilities, collaborators, `Important`), not every class. Use diagrams to communicate, the explorer to
investigate.

## More information

Docs: https://github.com/dburriss/haya-net/tree/main/docs (start at `index.md`).
- Attributes reference: `docs/reference/attributes.md`; concepts: `docs/explanation/concepts.md`
- CLI reference: `docs/reference/cli.md` and `docs/reference/cli-query.md`
- Tutorials: `docs/tutorials/getting-started-csharp.md`, `getting-started-typescript.md`
- How-tos: `docs/how-to/` (multiple systems, several apps in one project, CI, Backstage, Datadog, troubleshooting)
- Decisions: `docs/adr/README.md`
