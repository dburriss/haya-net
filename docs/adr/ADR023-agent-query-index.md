# ADR023: A persisted index for coding agents, queried from the CLI

Date: 2026-11-12  
Status: Experimental  
> Command renamed `haya cache build` and the flag/config/directory renamed to cache in ADR025.
Author: dburriss

> Landing in steps. The index, `haya index` and the analysis plumbing are on `main`; the query verbs described below are the PoC and are being replaced by the noun-verb CLI in `research/haya-query-cli-design.md`. Component links use the `uses` key (ADR022).

### Context
`research/agent-code-context.md` asks whether Haya's model can be exposed to a coding agent as small, query-shaped answers
instead of whole describe files. The evidence points to entity search first and traversal second: removing name and
keyword search over code entities cost about 19 points of file localization in LocAgent, while removing traversal cost
about 5. Natural-language summaries helped most for coarse routing across many repos. Haya already
has what those answers need (systems, apps, classes with responsibilities and collaborators, and dependencies between
classes at `--detail members`), but only as whole documents. Each command reads the solution, analyses it and writes its
output, and then the type graph that produced the dependencies is discarded.

The PoC needs three things: a way to keep the analysed model between runs, a way to find an entity by words, and a way to
walk the links around it. The research also says the baseline to beat is agentic grep, so the answers have to be small
enough to be worth reading.

### Decision
- **The CLI first, MCP later.** `haya index <sln>...` analyses the inputs and writes the index. `haya query find <terms>`,
  `haya query neighbours <id>`, `haya query get <id>` and `haya query impact <id>` read it. `impact` is the blast radius: the apps (and
  owning teams) that depend on an app, a system or a type's app, directly or transitively, found by following app level
  `collaborates` links inbound (a link is `From` depends on `To`, whatever the collaborator's direction). The users (`[User]`: people, agents, mobile apps) of the root or of any affected app are reported apart, so an app only a person calls does not read as "nothing depends on it"; they are not counted as apps or teams. An MCP server would be a thin wrapper over the same
  queries, so it waits until the CLI has been measured.
- **A persisted index in `.haya/index/`** (gitignored):
  - `index.json` holds the inputs, not derived views: `{ version, createdAt, inputs, describe, typeGraphs }`. `describe` is
    the describe document at `members` (ADR017, ADR018), and `typeGraphs` is the type graph of each app (nodes and edges,
    with lines). Loading it decodes the describe document, builds the graph with `Graph.ofApps` and then builds the index
    with `Index.ofGraph`, which is the same path as a fresh build.
  - `docs/<id>.txt` holds one text document per entity, for Ferret. The first line is the id, then the name, the kind and
    the FQN split into words (`PaymentService` becomes `payment service`), then the responsibilities, owner, system and
    collaborator names. `docs.json` maps each file to its entity id.
- **Search is Ferret's lexical (BM25) mode**, through the `Ferret` NuGet package (`FerretClient`, not `Ferret.Core`), over
  the `docs/` directory. Lexical mode needs no model download, so the index works offline. Ferret is referenced only by
  `Haya.Tool`; the index model itself does not depend on it.
- **Shared building blocks, not parallel code.** The index adds two things to the existing pipeline: the full type graph
  is kept instead of dropped, and the type graph is joined to the resolved graph. Everything else is reused:
  - `Inputs.loadApps` (in `src/Haya.Tool/Inputs.fs`) loads and merges the solutions, for `index` and for every other command;
  - `Descriptors.getAnalysisWithOptions` takes `{ Members; TypeGraph }` and returns the type graph with the descriptors,
    so `Members` implies one walk, not two;
  - `Graph.ofApps` builds the resolved systems, apps, components and edges;
  - `Index.ofGraph` (in `src/Haya.Core/Index.fs`) joins the type graph to the components, and builds the entities, the
    links and the lookups. It is free of reflection so it compiles under Fable.
- **Ids are stable and readable:**
  - `sys:<id>` for a system and `app:<id>` for an app, using the ids of `Graph.ofApps`;
  - `person:<id>` for a person collaborator;
  - `t:<FQN>` for a class or interface, with the assembly and `global::` stripped (`t:Shop.Ordering.CheckoutApi.CheckoutHandler`);
  - `~2`, `~3` after an id that another entity already has (the same name in two apps).

  An annotated class is one entity: its type node and its component are matched by name and source. A component known only
  from a describe file, with no type node, still becomes a `t:` entity, with no line.
- **Link kinds**, the only ones in the index:
  - `contains`: system to app, and app to type;
  - `references`: a type uses another type of the same app (from the type graph);
  - `inherits`: a base type or an implemented interface (from the type graph);
  - `uses`: between annotated classes of one app, carrying `via` (ADR018);
  - `collaborates`: between systems, apps and persons, carrying direction, protocol and label (from `Graph.Edge`). A class
    connects to the far node it calls or is called by.
- **An output budget.** Answers are compact text by default, with `--json` for tools. `find` returns at most 20 hits per
  page, one line each, and `--offset` pages on. `neighbours` is capped at 60 lines; past that it says how many lines were
  left out and how to narrow the query (`--edges`, `--depth 1`, `--direction`). `get` lists at most 30 neighbours per side.
  The target is 1 to 2 thousand tokens per call.
- **Refresh rules.**
  - A query reads `.haya/index/index.json` when it exists and `--refresh` is not given. It does not analyse anything.
  - Without an index, or with `--refresh`, it analyses the first of: the `--input` paths, the inputs recorded in `index.json`,
    or the single `*.sln` in the current directory. If none applies, it fails with "run `haya index <sln>`".
  - Every answer's header states the age of the index (`haya index · 3 h old · 114 entities`), so a reader can tell when it
    is stale. The index never watches the source.

### Search mode (experimental)
`haya index --search lexical|hybrid` (default `lexical`) chooses how `find` ranks, and records it as `search` in `index.json`
(an index without the field loads as `lexical`, so the format stays compatible). `hybrid` also builds Ferret's semantic index
(bge-small-en-v1.5, int8 ONNX, ~32 MB) and `find` fuses the BM25 and embedding rankings with reciprocal rank fusion;
`haya query find --mode lexical|hybrid` overrides the recorded mode. The model is not part of the index: it is downloaded on first
use into a per-user cache (`<local app data>/haya/ferret`, or `FERRET_MODEL_DIR`), and `FERRET_OFFLINE=1` forbids the download.
Lexical mode never needs it. Only `Haya.Tool` knows about Ferret; `Haya.Core` just carries the mode string. This is an experiment
to see whether vocabulary mismatch ("blocks dodgy orders" for `FraudCheck`) is worth a model download; `evals/retrieval.ts` measures
retrieval alone and the `cli-hybrid` eval arm measures it with an agent. Ranks are never thresholded on score.

### Consequences
- **.NET only.** `index` and `query` are `Haya.Tool` commands. The model and the query functions are Fable-safe in
  `Haya.Core`, so the TypeScript CLI can add `query` later by wiring its own loader to `Index.ofGraph`. Until then it is a
  gap against the TypeScript side (ADR005), tracked here, not hidden. `TypeNode` gained a `Line`, which the Bun analyser
  also fills in, so `bun run parity` still holds.
- **One solution is one app.** The describe model treats a solution as one app, so a multi-repo organisation is indexed
  as one solution per app, passed together (`haya index $(find ... -name '*.sln')`). An index of a single solution with
  several apps is not a supported shape here.
- **Staleness.** The index is a snapshot. Between a source change and `--refresh`, answers are as old as the index. The
  header shows its age, and a note on stderr (a trailing line over MCP) names the newest source file under the inputs that is newer than
  the index. A cache with no entities says so too. Neither rebuilds; the refresh rules above say how to update it. An agent that edits code and then queries
  should refresh first.
- **Lexical search by default; hybrid is experimental.** Ferret's lexical mode finds the words an entity was documented with: names,
  responsibilities and collaborator names. A question worded differently from the code ("slow" for `Deadline`) will miss
  in lexical mode; `--search hybrid` (see Search mode above) is the experiment for that. It is a change to the ranking in
  `Haya.Tool`, not to the model.
- **Filters apply to the whole ranking; exact names come first.** `find` with `--kind`, `--system`, `--owner` or
  `--lifecycle` filters every ranked document before taking a page, so an app outranked by its own types is still found.
  An entity whose name, id or full name equals the query (ignoring case, spaces, `_` and `-`) is listed first, systems and
  apps before types, even when the lexical window missed it. With a filter the search terms are optional. The lifecycle and
  tier are part of an entity's document, and a non-production lifecycle shows on an app's `find` line.
- **`impact` says why.** Each affected app carries the app it needs (one hop closer to the root) and the collaborator's
  data description, or the queue it consumes from with `--through-events`, so an agent need not check each hop with
  `neighbours`. In the evals, those checks and repeated `find` calls were most of the extra calls on architecture questions.
- **Annotated records are not found today.** `Roslyn.findClassesWithAttribute` only matches classes, so a `record`
  carrying `[Responsibility]` or `[Collaborator]` is not an entity. This is a known gap in the analyser, not in the index.
- **No publish or consume direction.** A `Collaborator` records who is on the other end and whether that app is upstream
  or downstream, not whether the interaction is publishing, consuming or calling. `haya query impact --through-events`
  (events as a dependency of consumers on the producer) therefore reads the collaborator's data description: a publish
  verb (publish, produce, emit, announce, send event, write to topic) on a collaboration with a `Queue` app means producer,
  anything else means consumer. It is a text heuristic (`Index.isPublish`) and will be wrong for a description that does
  not use those words. A future `Interaction = Publishes | Consumes | Calls` field on `Collaborator` would replace it; until
  then the default `impact` stays the plain inbound dependency graph, where publish and consume are both "depends on".
- **Size.** The index holds the describe document and the type graph, so `index.json` is larger than the describe output
  at `members`. It is local, gitignored and rebuilt on demand, so the size is acceptable; the measure is the output the
  agent reads, not the file.
- **Evaluation.** The sample data in `evals/sample-data` (C#, matched to `examples/org-explorer`) and its planted facts
  are the test bed. The go/no-go rule for the PoC is in the research doc (the evaluation section), not here.

### Alternatives considered
- **MCP first.** It would reach agents without a shell, but it would fix the query shape before anyone has measured it.
  The CLI keeps the same queries and is easier to read in a transcript.
- **Describe files as context.** Whole documents at `members` cost many tokens per question and carry no search. The
  research's baseline is an agent that greps and reads only what it needs, so the answers have to beat that in size.
- **Embeddings from the start.** Semantic search would catch vocabulary mismatch, but it needs a model and an offline
  story, and lexical search over one document per entity shows the value of the structure first.
- **Store the index in a database.** A file per entity works with Ferret as it is, is inspectable with `cat`, and needs
  no server.
- **Re-analyse on every query.** Simpler, and always fresh, but it costs the analysis time on every question
  (ADR018 measures it at a fraction of a second on the example, more on a large code base).

### Future
- `query` in the TypeScript CLI, on the same `Index.ofGraph`.
- An MCP server over the same queries.
- Decide from the evals whether hybrid becomes the default.
- Annotated records as entities, once `findClassesWithAttribute` takes records.
