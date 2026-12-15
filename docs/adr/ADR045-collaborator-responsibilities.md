# ADR045: A collaborator can name the responsibilities it uses or serves

Date: 2026-12-15  
Status: Accepted  
Author: dburriss  
Builds on: [ADR043](ADR043-capability-flows-across-apps.md) (flows across apps), [ADR042](ADR042-capability-pages.md) (capability pages), [ADR028](ADR028-important-attribute.md) (`Important`), [ADR030](ADR030-collaborator-interaction.md) (events)

### Context
ADR043 continues a capability's flow into another app by deriving the link from collaborators already declared: every class of the callee app that has
an upstream collaborator naming the caller takes the call. When the callee has several entry points naming the caller, the flow shows all of them,
wider than the truth. ADR043 named this over-approximation and said an explicit link would remove it.

ADR042 had rejected an explicit link as too heavy: it changes the attributes, both analysers and the describe format, and every codebase would need
annotating again. This ADR first kept the derivation as the default for links with no list. That was reversed (see Decision): the derivation drew
calls the code never said belong to a capability, so the flow now shows only calls that name their capability.

### Decision
`Collaborator`, `User` and `Important` take an optional `Responsibilities` list (C#: `Responsibilities = ["Takes payment"]`, TypeScript:
`responsibilities: ["Takes payment"]`). Each entry names a responsibility by its text, matched as capabilities are: trimmed and case-insensitive.
The semantics follow the direction of the collaborator.

- **Downstream** (this class calls the collaborator): the list is the responsibilities of the called app or system that the call uses. The call is
  drawn only with a non-empty list. The flow continues into the classes of the called app that carry those texts. A text the called app does not
  carry draws the app or system node but enters no class. A queue or topic continues into the classes that consume it and name the capability
  drawn, or a text the call names, in their upstream list.
- **Upstream** (the collaborator calls this app, and a `User` is always upstream): the list is the responsibilities of this app that the call serves.
  The collaborator is drawn, and its class entered, only when the capability being drawn is in its list, or when the caller's downstream link names
  that text. The same holds for callers found by walking back from a carrier.
- **No list: not drawn.** A collaborator that names no responsibility is not in any capability's flow, upstream or downstream, and starts no onward
  flow. The name matching of ADR043 (the callee names the caller) is removed from the flow. This supersedes the earlier "no list: unchanged" rule
  and the fallback from an unknown text to the derivation. Within one app the `Uses` walk between classes is unchanged; classes reachable only through
  a dropped collaborator disappear from the flow.
- **`Important`**: the list says the class is noteworthy for those capabilities. It is stored and shown on the capability page, in the explorer and in
  the queries (`show`). It creates no edge and no flow step.
- **A link naming a responsibility no app has** is a warning: `<class> links to the responsibility '<x>', which no app has`. The link then leads
  nowhere: the call is drawn to the app or system but enters no class.

### Formats
- Describe format 0.16: `responsibilities`, an optional list of strings, on collaborators and importants. Older files read as empty.
- Index format 0.9: the index keeps the lists. An older cache is rebuilt with `--refresh` or `haya cache build`.
- The graph json gains optional `responsibilities` on an edge and on the important entries of a component.

### Left out
- The CRC output (it lists collaborators by name and description).
- A LikeC4 step named after the responsibility (superseded by [ADR046](ADR046-likec4-capability-sequences.md), which adds it).
- Backstage and Datadog, which have no entity for it.
- A graph edge for `Important`: it is a note on a class, not a relationship.
- Changes to the derivation of `Uses` inside one app (ADR018).

### Consequences
- A flow is exact: every drawn call names its capability. A codebase that has not added lists sees collaborators vanish from capability flows
  (a capability with no calls says "No incoming or outgoing calls") until it annotates them; other outputs (CRC, diagrams, explorer) are unchanged.
- A responsibility renamed in one place leaves a stale link elsewhere. The warning for an unknown name catches this.
- Two attributes can carry the same information from either end (the caller names what it uses, the callee names what it serves); a downstream
  list reaches the carriers of its texts whatever the callee's upstream lists say.
