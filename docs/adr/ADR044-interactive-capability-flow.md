# ADR044: A capability's flow is a graph between systems, opened by a click

Date: 2026-12-15  
Status: Accepted  
Author: dburriss  
Supersedes: the static column svg of [ADR042](ADR042-capability-pages.md)  
Builds on: [ADR043](ADR043-capability-flows-across-apps.md) (flows across apps), [ADR030](ADR030-collaborator-interaction.md) (events)

### Context
The flow diagram of ADR042 was a static svg of columns: it drew classes and collaborators with no system boundaries, so a flow that crossed
several apps and systems was a wide, flat picture the reader could not fold away.

### Options considered
- **The Cytoscape explorer in the page.** Looks the same as the explorer, but needs the whole viewer bundle in every capability page (or a second
  bundle asset).
- **A sequence diagram** (numbered calls between columns). Tried first: it grows wide and tall with every participant and scrolls.
- **A graph drawn by the site's script in a box of fixed height (chosen).** Boxes in layers left to right by the column of their nodes (callers
  first), lines with arrows, boundaries round the apps of an opened system, pan and zoom instead of scrollbars.

### Decision
- The page holds the flow as json (the `flows` entry of the page's json, with `system` and `entity` added to each node) in a
  `<script type="application/json" class="flow-data">` after an empty `.flow-view`; `assets/app.js` draws it as svg. `SiteSvg` is gone.
- **Systems first.** Initially one box per system in the flow (callers, the capability's own system, what it calls). An app with no system,
  or a user, is a box of its own.
- **Click to open.** A system opens into its flow apps, inside a boundary labelled with the system; an app opens into its flow classes. A click
  on a boundary's label collapses it. A call is drawn between the deepest open boxes at its two ends, one line for all the calls between two
  boxes (its label is the call, or "n calls"; the tooltip lists them), a call inside one collapsed box is not drawn. A box with nothing to open
  links to its page.
- **A box of fixed height** (480px, no scrollbars): drag to pan, the buttons or Ctrl/⌘ and the wheel to zoom (a plain wheel keeps scrolling the
  page), Fit, and Full screen. The view is fitted again when a box opens or closes. Events are dashed.
- Without script the list of calls under the diagram says the same; the diagram is not drawn.
- The open state is not kept in the address.

### Consequences
- The diagram needs script; the pages and the list of calls do not.
- Both CLIs write the same page bytes (the drawing is done in the browser).
- The look follows the site's css, so it matches the explorer in colour scheme but is not drawn by it.
