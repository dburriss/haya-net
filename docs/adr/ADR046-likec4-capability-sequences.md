# ADR046: The LikeC4 export has a sequence view per capability

Date: 2026-12-15  
Status: Accepted  
Author: dburriss  
Builds on: [ADR040](ADR040-likec4-export.md) (LikeC4 export), [ADR042](ADR042-capability-pages.md) (capability pages), [ADR043](ADR043-capability-flows-across-apps.md) (flows across apps), [ADR044](ADR044-interactive-capability-flow.md) (interactive flow), [ADR045](ADR045-collaborator-responsibilities.md) (responsibilities on collaborators)

### Context
`haya likec4` exports systems, apps, users and their relationships (ADR040), but nothing of the capability flows the site draws (ADR042 to ADR045). LikeC4 has dynamic views with a `sequence` variant, which show a flow as steps between participants. ADR045 listed "a LikeC4 step named after the responsibility" as left out; ADR045 now names the responsibilities a collaboration uses, so the step can carry them.

### Decision
The export adds one dynamic view per capability, `variant sequence`. The flow is the one the site draws (reused, not derived again).

- **Participants** are the apps, systems and users already in the `.c4` model. A class maps to its app, so steps between classes of one app vanish. A callee system entered into an app of that system is replaced by that app (LikeC4 forbids a step between an element and its descendant). Queues and topics are apps of kind `queue`, so they are ordinary participants. ADR040's "classes are not exported" stays true.
- **Steps**: one per flow edge between two different participants, in the site's order (breadth-first from the capability's carriers: upstream callers first, then downstream, across apps). Exact duplicates are dropped. LikeC4 numbers the steps itself.
- **Step title**: the collaboration's label and the responsibilities it names, `Label · Responsibility, Responsibility`; either alone when the other is empty, `calls` when both are. An event gets ` (event)` appended; there are no new relationship kinds.
- **View id and title**: id is `capability_<slug>`, the capability's site slug (unique and stable, `-2` for clashes) behind a prefix so it never starts with a digit or clashes with `index` or `<system>_view`; hyphens are valid in LikeC4 names. Title is the capability text; description lists the providing apps. Views follow the system views, in the site's capability order.
- **Several providing apps**: one view per capability; the steps of each providing app's flow are joined in app-name order, then deduplicated.
- **Omit empty**: a capability whose flow has no steps gets no view.
- **Limit**: the flow stops at 6 app hops (ADR043); the view ends there, as the site does, with no marker.
- **`--system`**: a capability view is emitted only if every participant is in the reduced model; a partial sequence would mislead.
- **No `parallel` blocks and no return arrows**: the derived flow records structure, not timing, and responses are unknown, so either would be invented.
- **No new flag or config key.** The command always analyses at members detail, because the flow needs the dependencies between classes. `site generate` builds `catalog/model.c4` from the persisted apps (already at members detail), so it gains the views too.

Example (`examples/dotnet/Example.sln`):

```
dynamic view capability_handles-order-processing {
  variant sequence
  title 'Handles order processing'
  ordering.payments_api -> ordering.payment_events 'PaymentCompleted · Turns each completed payment into a receipt to send (event)'
  ordering.payment_events -> ordering.receipt_worker '...'
  ordering.receipt_worker -> email 'Send receipt · Sends a receipt for each paid order'
}
```

### Left out
- Parallel blocks, return arrows and numbered or grouped steps.
- A flag to turn the views off or to analyse at a lighter detail.

### Consequences
- Every `likec4` run analyses members, on both stacks, so it is slower than before on large codebases (previously apps detail). The model and existing views are unchanged; only the `dynamic view` blocks are new.
- A capability whose collaborators name no responsibility (ADR045) has no flow and so no view.
- Views were checked with LikeC4 1.61.1 (`likec4 validate`).
