# ADR030: `Interaction` marks a collaboration as publishing or consuming events

Date: 2026-12-08  
Status: Accepted  
Author: dburriss  
Builds on: [ADR023](ADR023-agent-query-index.md) (`impact --through-events`), [ADR024](ADR024-query-cli-grammar.md) (`uses`, `used-by`), [ADR027](ADR027-app-and-user-attributes.md) (`User`, diagnostics with a location)  
Replaces: the text heuristic (`Index.isPublish`) and the `Queue`-kind requirement of ADR023's `--through-events`

### Context
`haya app impact --through-events` has to know that A publishes to a broker and B consumes from it. A `Collaborator` only recorded who is
on the other end and which way the data flows, so the index guessed from words in `DataDescription` (publish, produce, emit, ...) and
only looked at brokers declared as their own `[App(Kind = AppKind.Queue)]`. That was wrong for descriptions that did not use the
words, and it asked users to declare a broker app they may not own. In the evals it was the weak spot of the blast radius question.
Looking at it again found three more faults: the broker itself was listed as an affected app, a consumer's link to its broker was stored
as an incoming link so `app uses Consumer` showed nothing while `app used-by Consumer` showed the broker, and the walk had never been
tested past one hop of events.

### Decision
**An `Interaction` property on `Collaborator`** (and so on a custom attribute's `CollaboratorDefaults`), `Unspecified | Publishes | Consumes`;
TypeScript `interaction: Interaction.Publishes`, an enum exported next to `Direction`.
- `Unspecified` (the default) is an ordinary call, and `Direction` says who calls whom, as before. There are no `Calls` or `CalledBy`
  values: `Direction` already says that.
- `Publishes` implies `Downstream` and `Consumes` implies `Upstream`. The analysers store the implied direction in the descriptor, so the
  diagrams, Backstage and Datadog read it as they always have.
- A `Direction` written on the attribute that contradicts the interaction (`Publishes` with `Upstream`, `Consumes` with `Downstream`) is an
  error with the file, line and column of the `Direction` (C#, Roslyn attribute syntax) or of the decorator (TypeScript). Writing the
  implied direction is allowed. The check is `Interaction.problems` in `Haya.Core`, run by the C# analyser, like `UserDeclaration.problems`;
  the TypeScript analyser has the same rule inline with its `problemAt`. It needs the direction *as written*, which the descriptor does not keep
  (it holds the resolved one), so it cannot be a check on the model alone.
- **A `User` may not have an `Interaction`**: it is an error. A user is upstream and only calls the application; there is no event a person
  publishes or consumes in this model. In C# `User` derives from `Collaborator`, so the property exists on it and the analyser rejects it
  (as it does `Direction` and `System`); in TypeScript it is left out of `UserOptions` and the analyser says so if it is written anyway.

**The event rule** has no dependence on `AppKind`: if A `Publishes` to X and B `Consumes` from X, B is affected when A is down. X is whatever both
name: an app (with or without `Kind = Queue`), a system, or a collaborator-only broker with no `[App]` of its own. Nothing is read from
the kind of X or from any text. `Index.isPublish` and the queue-kind test are removed (a breaking change, the project being in beta, with no fallback).
- **The walk is multi-hop.** A consumer reached through events can itself publish, and what depends on it (plainly or through events) is
  affected at later hops.
- **The broker is the way through, never an affected app.** `Affected.Queue` names it, as before; it is not a row.
- `--through-events` on code whose links to a queue have no interaction still walks the plain dependents, and prints one trailing note
  (JSON: `unmarkedQueueLinks`) when the index has links to an app of kind `Queue` that say neither `Publishes` nor `Consumes`, with what to add. It is a
  note only: nothing is guessed. A link to a broker that is not of kind `Queue` and has no interaction is not noticed.

**Stored direction.** A graph edge and an index link run from the caller to the callee: "From depends on To", and impact follows them
inbound. An `Upstream` collaborator used to be stored reversed (the other node is the caller). For a consumer that put the broker as the
source and the consumer as the target, which is why `uses` showed nothing for the consumer and why the broker became a dependent of it.
Now a publisher *and* a consumer both have an edge **from the app that declares it to the broker**, whatever the direction, and the
edge carries the `interaction`. Reasons:
- Both depend on the broker: if it is down the publisher cannot publish and the consumer receives nothing. So `app uses Publisher` and
  `app uses Consumer` both list the broker, `app used-by Broker` lists both, and impact of the broker lists both, with no special case.
- The dependency a consumer has is on the broker, not the other way round; the "upstream" it declares is about the flow of data, which
  `Direction` (and the diagrams, which still draw the arrow from the broker to the consumer) keeps.
- Plain impact is unchanged for every other link: only `Upstream` with `Interaction = Unspecified` is stored reversed.
- The explorer's graph gets the same edge (`interaction` on it, graph 0.10). Backstage and Datadog still use `Direction`: a consumer's
  `Upstream` there says the broker `dependencyOf` it, as any upstream collaborator did before; they have no event concept.

**Formats.** Describe 0.11: an optional `interaction` (`Publishes` or `Consumes`) on a collaborator, left out when unspecified and read as
unspecified when missing. Graph 0.10: the same on an edge. Persisted index 0.4: the index is rebuilt from the describe document, so an
older cache has no interactions; it is refused as written by another version and rebuilt, as for any other index change. The query
JSON and the compact text show it on a collaboration (`publishes "x"`, `consumes "x"` in place of `collaborates "x"`).

**Out of scope.** `Owner` on a collaborator that names an app of its own does not reach `impact`'s owner/teams, and a collaborator whose `System`
names a system that is not ours, with no apps, is a system node in `impact`: both are unchanged here.

### Consequences
- Code that relied on the data description to mark producers must add `Interaction`. The evals' sample data has it (one publisher and
  six consumers of `OrderEvents` and `CatalogEvents`), and `evals/blast-check.ts` and `evals/arch-check.ts` follow the same rule from the
  describe files, so the event-chain tasks (S23-S26) and the architecture tasks agree with `haya app impact --through-events`.
- A broker needs no `[App]`: a `Collaborator` on each side is enough, which is also how most teams model it.
- Both sides must name the same broker (the same `Name` and `System`, ignoring case). A topic modelled as two differently named
  collaborators is two nodes and is not followed.
- Direct app-to-app events work the same way: A `Publishes` to B and C `Consumes` from B affects C when A is down. A `Publishes` to B
  and B `Consumes` from A are two different nodes (B and A) and are not joined; name one node on both sides.
- `User` does not get the new property in TypeScript, but does in C# (inheritance) and is rejected there.
