# ADR038: Code metrics: lines, cyclomatic and cognitive complexity per annotated type and per app

Date: 2026-12-14  
Status: Accepted  
Author: dburriss  
Amended by: [ADR039](ADR039-describe-carries-system-metrics.md) (persistence: describe 0.14 and index 0.6)  
Builds on: [ADR018](ADR018-component-dependencies.md) (the type graph), [ADR023](ADR023-agent-query-index.md) and [ADR024](ADR024-query-cli-grammar.md) (the index), [ADR027](ADR027-app-and-user-attributes.md) (which app a class belongs to)

### Context
Haya says what is annotated and who depends on it, not how large or tangled the code is. Crossing size and complexity with blast radius shows the
systems that are both hard to change and costly to break (see the [exploration notes](../../research/code-metrics-and-cognitive-load.md)). Both
analysers already visit every type declaration, so the numbers are cheap to compute; the decisions are what to count, where to keep it, and how to
add it up without misleading.

### Decision
**Four measures, in two layers.** Per annotated class (with `--detail members`) and per app over every analysed type (when the `Metrics` switch is on).
The analysers store raw values and the shared `Haya.Core` code does all the arithmetic:
`Loc`, `Lloc`, `Cc` and `CogC` (each summed over the type's members), `Methods` (members with a body), `MaxCc` and `MaxCogC` (the worst single member).
`None` means not measured; it is never 0.

**Definitions** (identical in both analysers, pinned by shared fixtures):
- `Loc`: physical lines from the declaration's first token (decorators and attributes included, leading comments excluded) to its last line. Partial classes sum their parts.
- `Lloc`: lines in that span that hold at least one token, so no blank or comment-only lines. A multi-line token counts every line it spans.
- Members measured: methods, constructors, accessors and operators with a body (block or expression). Lambdas and local functions fold into the enclosing member. Members with no
  body add nothing to `Methods`. Field and property initialisers (and arrow-function properties) are not measured.
- Nested unannotated types fold into the annotated owner; a nested annotated type is its own entity and is left out of its owner.
- `Cc` (McCabe): per member, 1 plus each `if`, `else if`, loop, `case` label or switch-expression arm (not `default`), `catch`, `?:`, `&&`, `||`, `??`, `??=` and C# `when`.
  Not counted: `?.`, `is`/`and`/`or` patterns, `finally`, `using`.
- `CogC` (SonarSource): per member, +1 for `if`/`else if`/`else`, `switch` (once), loops, `catch`, `?:` and each run of like logical operators, plus the nesting depth for
  `if`, `?:`, `switch`, loops and `catch` (not `else`). Lambdas raise the nesting level without adding. Deliberately omitted in this version: the recursion and `goto` increments.
- Generated code is skipped as the type graph already does. Test code is left out of the app aggregate: C# projects with `IsTestProject`, a test-framework reference or a name ending
  `.Tests`, `.Test` or `.UnitTests`; TypeScript files named `*.test.ts` or `*.spec.ts`, or under `__tests__`, `test` or `tests`.

**Adding up.** Roll up the raw sums (and take the maximum of the max fields), then divide. Never average averages. Zero methods shows as `-`, not 0.
Derived measures: typical method (`Cc/Methods`, `CogC/Methods`), density (`CogC` and `Cc` per 100 `Lloc`), worst method, mean type size, and the annotated share
(`AnnotatedTypes/Types`, annotated `Lloc/Lloc`).

**Which types count toward an app.** The app's own projects (the set its type graph holds, from `Partition.appsWith`) count once. Types of a project that belongs to no single app
(it declares several apps, or declares none in a solution with several) count in every app whose annotated classes reach them, walked over the type edges and stopping at annotated
classes. A system counts distinct types, so overlap is not counted twice; types no app reaches are reported once as `Unplaced`. The sharing is one `Haya.Core` function used by both shells.

**Where it is switched on.** A `Metrics` switch beside `Members` and `TypeGraph`, off by default, so `crc`, `backstage`, `datadog` and the non-html `diagram` formats cost nothing and are unchanged
(checked: their output for the examples is byte-identical before and after). On for `describe --metrics` (a class's own metrics also need `--detail members`), `diagram -f html`, and the cache build, so the
explore commands, MCP and `site generate` / `site serve` show them. The measuring is syntactic: it binds no code. With the switch on and nothing else asking for edges, the type graph is built from
declarations only. The TypeScript analyser leaves Haya's own annotations package and test files unmeasured, as the C# one leaves test projects.

**Persistence** (the cache reload below is replaced by [ADR039](ADR039-describe-carries-system-metrics.md): the roll-ups are worked out from the described apps). Describe format 0.13 (optional `metrics`), index format 0.5. Per-type values are kept on every measured type node, because the cache reload recomputes the roll-ups from the
persisted type graphs; they are not put on entities of unannotated types and no query prints them.

### Consequences
- Both analysers must count the same constructs: `bun run parity` compares `metrics`, and the golden fixtures are written once and translated.
- Old caches are rejected (index 0.4 to 0.5) and are rebuilt once. Old describe files still read.
- App totals in a project shared by several apps can overlap by design; the system total cannot.
- `Index.Unplaced` (the types of shared projects that no app reaches) is shown by `system ls` (text, compact and the JSON `unplaced`) and by the site's overview and systems list.
- The site's page documents keep version 0.1: `metrics` is an optional key added to them, and an app document has an optional `classes` (each measured class's own metrics). The site's explorer is always built at members detail, so the class panel shows them; it falls back to components when a describe-built cache holds no members. Code Metrics is the last section of every page and panel.
- Viewer heat colouring is decided: the explorer can colour system and app borders by a metric, by percentile rank (ADR012 extended; see [Complexity colours](../explanation/complexity-colours.md)). The graph document is 0.11 (`metrics` on app and system nodes and on components).
- Not decided here, tracked in the research notes: `haya hotspots`, a cognitive-load composite, a threshold-based share of complex methods.
