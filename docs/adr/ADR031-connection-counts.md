# ADR031: Connection counts on app rows, and `--unused` / `--no-uses`

Date: 2026-12-08  
Status: Accepted  
Author: dburriss  
Builds on: [ADR023](ADR023-agent-query-index.md) (the index, `impact`), [ADR024](ADR024-query-cli-grammar.md) (`ls`, `uses`, `used-by`, filters), [ADR030](ADR030-collaborator-interaction.md) (broker links)

### Context
`app ls` printed `name — summary`, so a listing said nothing about relationships. "Which apps does no other app depend on" or "which
depend on nothing" had no single query: the agents of the evals ran `app used-by <app>` or `relations` once per app (53 calls for one
answer in H01; 54 turns on the cli arm, 58 on the mcp arm). The same missing data hurts the ranking and counting tasks.

### Decision
- **Three counts on every app row** of `ls` and `find`, and so of the MCP `find` (which shares `Query.ls`):
  - `uses`: the entries of `app uses <name>` at depth 1;
  - `used-by`: the entries of `app used-by <name>` that are not users;
  - `users`: the `[User]` entries of `app used-by <name>`: people, mobile apps and agents.
  Users are never apps, so they are not in `used-by`; `used-by + users` is the length of `app used-by`. The counts are made by the walk
  the verbs make (`Index.neighbours` over `Collaborates` links, class level nodes left out), not by a second definition, so they cannot
  drift. A test checks it for every app of a fixture, and it was run on the 52 apps of `examples/org-explorer/describe` (52 of 52 equal).
- **System nodes count.** An app that names an external service as a system with no app (DHL, SendGrid) has that system in `app uses`, so it counts in
  `uses`. We care that something is used; where the granularity of what is missing, a system is still a use. The same goes for externals.
  A broker is used by its publishers and consumers and a consumer uses its broker (ADR030). A collaborator-only broker with no `[App]` is an app node
  and has counts. Systems, owners and types have no counts (a system's apps carry theirs when `system show` lists them).
- **Formats.** Compact puts the counts before the summary, so a clipped line keeps them: `AuthApi uses 2 used-by 3 users 1 — Signs customers in`
  (no separators: the shortest form that stays unambiguous, and explicit zeros because `used-by 0` is the answer to some questions). Text has them as one
  column, `uses 2 · used-by 3 · users 1`. JSON adds `uses`, `usedBy` and `users` to the app row, with no schema bump.
- **Filters `--unused` (used-by 0) and `--no-uses` (uses 0)**, switches on `app ls` and `find`, `unused` and `noUses` on the MCP `find`. They
  are rejected on the other nouns, like any filter a noun lacks. Together they keep the isolated apps. A user does not make an app used: an app
  only a person calls is `unused`, as the evals' H01 says. We chose two zero tests over `--min-*`/`--max-*`: every question asked is a test for zero,
  and min and max would add four flags. Counting and ranking read the counts.
- **No index change.** The counts are computed from the links already in the index, so the persisted index stays 0.4 and no cache is rebuilt.

### Consequences
- H01 (apps nothing depends on) is `app ls --unused`; the 14 apps are exactly its expected set. H02 is not a plain `--no-uses`: it also excludes data stores
  and topics (kinds Database and Queue), the apps that are only named by another, and treats external services as non-apps, so with system nodes counting
  the three gateways that call only external services (CarrierGateway, EmailGateway, SmsGateway) have `uses` above 0. The counts and `--no-uses` narrow it; the rest is
  `--kind` and reading the links.
- A `uses` count above 0 does not say the thing used is an app: it can be a system node. `app uses` shows which.
- The cost is about 25 characters per app row: the compact `app ls` of the 52 apps of the org explorer grows from 4,046 to 5,346 characters (measured; roughly 400 tokens).
- TypeScript: the Bun CLI has the flags and the Fable-compiled `Haya.Core` makes the counts, so both stacks answer the same.
