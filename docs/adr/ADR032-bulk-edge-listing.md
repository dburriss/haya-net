# ADR032: Bulk edge listing: `app ls --edges`

Date: 2026-12-09  
Status: Accepted  
Author: dburriss  
Builds on: [ADR031](ADR031-connection-counts.md) (the counts), [ADR023](ADR023-agent-query-index.md), [ADR024](ADR024-query-cli-grammar.md), [ADR030](ADR030-collaborator-interaction.md)

### Context
With the counts of ADR031 an agent skips the leaf apps, but still makes one `app uses` call per remaining app. In the connections eval (360 runs) 59% of
the haya calls were such per-app `uses`, `used-by` and `relations` loops, and 102 runs made 10 or more calls of one verb on tasks that need the whole
edge list. One call that returns every app's outgoing names replaces about 35 calls with one or two.

### Decision
- **`--edges` on `app ls` and `find`, `edges` on the MCP `find`.** Each app row gets `UsesNames`: the names `app uses <name>` lists at depth 1. It is computed
  by the walk the counts use (`Index.neighbours` over `Collaborates`, class level nodes and users left out), extracted into one helper that both the counts
  and the names call, so the two cannot drift. Distinct, in name order. System nodes and brokers are in it, as in `app uses`. Only the rows returned
  (after `--limit`/`--offset`) are computed.
- **Outgoing only.** `used-by` is the same list from the other end, so one direction carries the whole edge set; listing both would double the output.
- **A field on `Row` and a member of `Filters`, not a new verb.** `Filters.Edges` is not a filter, but "apps only, rejected on other nouns, listed in the
  error" is exactly what the filter machinery does, and putting it there leaves `QueryAnswer`, the Bun request mapping and the MCP argument handling untouched.
  The cost is a slightly wrong name; the doc comment says so.
- **Formats.** Compact appends ` -> A, B` as the last thing on the row, after the summary and location: the row stays one greppable line starting with the id,
  the counts keep their place (ADR031) and the names are a tail an agent reads last. An app that uses nothing says ` -> (nothing)` so absence is
  explicit, as the zero counts are. Text adds a `-> A, B` cell to the app row. JSON adds `usesNames` (a list; empty when none), only when edges were
  asked for, so the default output is unchanged.
- **Bare names.** The names are `Name`, as `app uses` shows them; two apps of one name in different systems are not told apart in the list (the JSON row
  has `system`, and `app show` of the name reports the ambiguity). The org explorer has none.
- **MCP.** `edges` is in the `find` description, `argNames` and the declared input schema, as booleans, together with `unused` and `noUses`, which had been
  left out of the schema (a client that validates arguments rejected them). `optBool` takes `"true"` as well. `edges` with another `entity` is the same
  error a filter gets (`does not take 'edges'`); with no `entity` and no terms it lists apps.
- **No index change.** Persisted index stays 0.4.

### Consequences
- Size on the 52 apps of `examples/org-explorer/describe`, compact `app ls`: 5,385 characters without, 6,497 with `--edges` (+1,112, about 280 tokens); the
  JSON is 26,529 characters with it. Measured with the header line.
- The edges equal `app uses <app>` for 52 of 52 apps (checked by comparing the JSON of both), and for every app of the fixture of `EdgesTests`.
- H07-type questions (every dependency is a database) and H12-type (pairs of systems) are answerable from one JSON `app ls --edges` call, because the JSON
  row also has `appKind` and `system`; in compact the system is only in the id and the kind needs `--kind`, so those are two calls.
