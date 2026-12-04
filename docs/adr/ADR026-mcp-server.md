# ADR026: An MCP server for coding agents, over the query index

Date: 2026-12-01  
Status: Accepted  
Author: dburriss  
Builds on: [ADR023](ADR023-agent-query-index.md) (the index and the first queries), [ADR024](ADR024-query-cli-grammar.md) (names, the compact format), [ADR025](ADR025-cache-command.md) (the cache)

### Context
ADR023 kept an MCP server back until the CLI had been measured: a server would fix the shape of the queries before anyone had
seen them used. ADR024 left the agent-facing surface, MCP or CLI, to the evals. The evals now have a `cli` arm (agents with a
shell running `haya`) and an `mcp` arm (agents with the same data as tools and no shell), so the question can be asked.

Some agent hosts give a model tools and no shell, so the queries must also be reachable as tools, and the tool schema tells the
model what to ask for. The cost is a second way in, which must stay the same queries, and a protocol to implement correctly.

### Decision
- **A subcommand of `Haya.Tool`, not a separate project.** `haya mcp` shares the analysis, the cache build and the first-build
  path with the other commands. A separate project would reference the same Roslyn, Ferret and cache code, and would ship a
  second tool to install for the same data.
- **The spec is pure and lives in `Haya.Core`.** `McpTools.fs` holds the four tools as data: name, description, JSON Schema
  (as text), the argument handling and the answer of each call (`runWith`, `run`). It has no I/O and no System.Text.Json, so it
  compiles under Fable and the Bun side can reuse it later.
- **The answers are shared with the CLI.** `QueryAnswer.fs` is extracted from `Haya.Tool`: resolving a name, running a `Query`,
  rendering and choosing the exit code. The CLI parses its flags into a `QueryAnswer.Request`, and `McpTools` calls the same
  functions, so `haya find` and the `find` tool cannot disagree. `haya find` behaves as before.
- **The transport is in `Haya.Tool`.** `Commands/Mcp.fs` uses the official ModelContextProtocol C# SDK 2.4.0 with its low-level
  handlers (`WithListToolsHandler`, `WithCallToolHandler`) over stdio, hosted by `Microsoft.Extensions.Hosting`. A spike measured
  the initialize handshake at about 0.16 s and the `tools/list` reply at about 800 tokens. The SDK does the JSON-RPC framing,
  the handshake and the protocol version.
- **Four tools, with names rather than ids.** `find(terms, ...)`, `show(name, ...)`, `relations(name, direction, depth, edges, expand)`
  and `impact(name, throughEvents)`. Each takes `entity` (`system`, `app`, `owner`, `type`; `app` and `system` for `impact`) to narrow the
  kind. A name is the one the docs and diagrams show, as in the CLI; an id still works. Arguments are checked against the
  schema: an unknown argument is refused, not ignored.
- **Resolution across kinds.** When `entity` is left open, `Resolve.resolveAmong` (`resolveAny` over all four kinds) tries each
  kind. An exact name that belongs to exactly one kind wins over prefix matches in the other kinds (a system `Billing` beats an
  app `BillingApi`). Several kinds with the exact name, or several matches in one kind, are ambiguous and the answer lists
  every candidate in the form to repeat.
- **Resolution and completeness are in the answer.** The first line says `Resolved '<input>' to <kind> <name>` when the name
  was not an exact match. `relations` ends each tree with `Complete at depth N: ...`, `impact` ends with `Complete: ...` giving the
  counts of the other reading (dependencies or events), and `find` says `N shown of M`. One call should settle the question, so the
  agent does not need a second call to learn how complete the first was.
- **Errors are answers.** An unresolved or ambiguous name, invalid arguments and an unknown tool all return `isError: true` with
  the candidates or the valid values. They are never protocol errors, and the session goes on.
- **The cache is loaded when it is needed.** The server starts at once and analyses nothing. The first call loads
  `index.json`, or builds it when there is none, in one background task. A build that is not done within 45 seconds answers
  `Cache is building ..., retry in ~30 s` (not an error), and later calls wait on the same build. Each call compares the
  modification time of `index.json` and reloads when another process rebuilt it. `--refresh` rebuilds at the first call.
- **Staleness is in the answer.** When an input is newer than the cache, every answer ends with `cache is older than X.sln; run haya cache build`.
  The server does not rebuild on its own. Progress lines of a build go in front of the answer, because an agent does not see stderr.
- **Compact text only.** The answers are the compact format of ADR024, without its `haya index ·` header. No JSON and no text
  format through MCP: the output is what the evals measured, and a second format is a second contract to keep.
- **stdio only.** The server reads and writes stdin and stdout. Before the transport starts, `Console.Out` is pointed at stderr,
  so stdout carries JSON-RPC only and a stray print or a Roslyn warning cannot corrupt it.

### Consequences
- **Haya.Bun has no server.** The Fable-compiled core (`Index`, `Resolve`, `Query`, `QueryText`, `QueryAnswer`, `McpTools`) is
  ready, but the Bun CLI has no loader and no server yet. This is the gap ADR024 recorded for the CLI verbs, and it stays a gap here.
- **New dependencies in the tool.** The SDK and Microsoft.Extensions.Hosting are added to `Haya.Tool`, so the package is larger.
  The size has not been measured.
- **The tool list costs context on every session.** About 800 tokens for `tools/list` in the spike. The schemas are kept short
  and the descriptions say what to ask first.
- **Benefit over the CLI: fewer turns, no clear cost saving.** The first comparison (Haiku 5.5, 70 tasks, before the gaps below were
  closed) showed no benefit: cost per run 8-20% higher, turns -4% to +4%, hard accuracy about 1.6 of 44 tasks lower, every interval
  including zero. After the fixes, `mcp` against `cli` on the same harness
  ([research/mcp-vs-cli-results.md](../../research/mcp-vs-cli-results.md), follow-up): accuracy level or better; turns -12.5%
  (H23-H32, Haiku), -23.9% (40-task slice, Haiku) and -31.0% (30 tasks, Sonnet 5.5, 1 repeat); cost -10% and -17% on Haiku and
  -3% (interval includes zero) on Sonnet. The long whole-graph walks gain most (50-68 turns down to 10-14). The samples are small and
  partly chosen from earlier movers, the `mcp` arm has no Bash tool (a confound of about 1.5K tokens per turn), and Opus was not run.
  Claim fewer turns, not a cost saving across models; the decision to ship stands on what the server removes (a Bash tool, shell
  quoting and id lookups for the agent).
- **Known gaps found by the evals:** ~~`find` cannot list everything~~ (closed: `find` lists by `entity` or a filter without terms, and `*` means no terms; 26% of `mcp` runs had tried `terms: "*"`). ~~ids printed as `app:name` are not accepted without the prefix~~ (closed: `Resolve` also tries the kind prefix, so `name=ordering_orders_db` works; an exact name still wins over a bare id). ~~filtered listings carry no completeness line~~ (closed: every `find` listing ends with `N shown of M`, and a truncated one says how to see the rest). No gaps from the evals are still open. See the results note.
- **Staleness is visible, not fixed.** An agent that edits code and then asks gets the old answer with a note. Refreshing is up to
  the person or the agent (`haya cache build`).
- **Answers are compact text only.** Agents that want the structure need the CLI's `--json`. A JSON form for MCP is not built.
- **Not covered:** the TypeScript side (no server, see above), the `neighbours` and `get` verbs of ADR023 (the noun-verb tools
  cover them), and a transport other than stdio.

### Alternatives considered
- **Hand-rolled JSON-RPC.** It would avoid the SDK and its dependencies, but the handshake, the protocol versions, the tool list and
  the error codes would be ours to get right and keep right. The SDK is the maintained implementation of the same protocol.
- **A separate project for the server.** It would keep the tool smaller for CLI users, but it would have to reference the same
  analysis, cache and Ferret code and would be a second package to ship and install for the same data.
- **Two tools for relations, `uses` and `used-by`.** It makes the names more literal, but it doubles the tool list the agent reads
  on every session and splits the completeness reading across two calls. One `relations` tool with `direction` keeps the list short.
