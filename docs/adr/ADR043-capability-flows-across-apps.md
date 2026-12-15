# ADR043: A capability's flow continues into the apps and systems its collaborators reach

Date: 2026-12-15  
Status: Accepted  
Author: dburriss  
Builds on: [ADR042](ADR042-capability-pages.md) (capability pages), [ADR018](ADR018-component-dependencies.md) (the call graph), [ADR030](ADR030-collaborator-interaction.md) (events)

### Context
The flow of ADR042 stops at the first collaborator a capability calls. The useful question is usually wider: the call goes to another app,
often in another system, which takes it and calls on. The model already has the ends of that call: a downstream collaborator in one app that names
the other, and an upstream collaborator in the other that names the first (or the queue or topic they share).

### Options considered
- **An explicit link** (a flow name, or a collaborator that names the responsibility it uses). Exact, but it changes the attributes, both analysers
  and the describe format, and needs every codebase annotated again.
- **Derive it from the collaborators** that are already declared. No new data; imprecise only when the callee app has several entry points that
  name the caller.

### Decision
Derive it, and keep the explicit link as a later refinement.

- A collaborator that a flow calls (`callee`) is followed into app `T` when
  - it is `T` itself, or the system `T` is in, and a class of `T` has an upstream collaborator naming the calling app (or the calling app's system); or
  - a class of `T` has an upstream collaborator that is the same node (a queue, topic or broker both sides name: events are followed this way too).
- Those classes of `T` take the call: they are drawn after the collaborator, and the walk over the call graph (ADR018) continues from them to their
  own downstream collaborators, which are followed in the same way.
- An app is entered once per flow and at most 6 apps deep, so two apps that call each other do not loop.
- A class says which app it is in (its second line) when a flow spans more than one app; the json nodes have `app`.
- When the callee app has several classes that name the caller, all take the call: the flow shows what can happen, not which entry point is hit.

### The direction of a class's link
A class's link to a collaborator had the direction of the edge it was on. When both apps declare a call, the edge is written twice, once per side,
and each class got both directions, so the entry class of the callee looked like a caller too. The link now has the direction of the class: a class at
the calling end of an edge is downstream, one at the called end is upstream, except that a consumer of events is upstream and a publisher downstream
whichever end it is at (ADR030). The index format is 0.8 (an older cache is rebuilt once). App-level links are unchanged.

### Consequences
- A flow can be wider than the truth when the callee has several entry points naming the caller. A link from a collaborator to the responsibility it
  uses would remove that; it is not part of this decision.
- A call to an app or system that is not in the analysis ends at the collaborator, as before.
