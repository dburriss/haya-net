# ADR042: A page for each capability, with the flow of calls into and out of it

Date: 2026-12-15  
Status: Accepted (the diagram: superseded by [ADR044](ADR044-interactive-capability-flow.md))  
Author: dburriss  
Builds on: [ADR018](ADR018-component-dependencies.md) (dependencies between annotated classes), [ADR033](ADR033-site-generation.md) (the site)

### Context
The Capabilities page of the site is one table: each distinct responsibility text, with the apps that provide it. It does not say how a
capability is reached or what it calls, although the model has that: collaborators have a direction (who calls whom), and annotated classes
reach each other through the code (ADR018). A reader asking "who triggers this, and what does it end up calling?" had to read the CRC of every
app and follow the dependencies by eye.

### Options considered
- **Same class.** Relate a capability to the collaborators declared on the classes that carry it. No new data, but the controller that takes
  the request and the gateway that calls the provider are rarely the class that carries the responsibility, so most capabilities would show
  nothing.
- **An explicit link** (a `Responsibility = "..."` on `Collaborator`). Exact, but it changes both attributes, both analysers, the describe
  format and every annotated codebase.
- **The call graph.** The dependencies between annotated classes are already in the index (`Uses` links, with the unannotated types between).
  Chosen.

### Decision
- **One page per capability**, at `capabilities/<id>/index.html` with an `index.json` beside it, `<id>` being the row id of the Capabilities
  table. The table links to it and a search hit opens it (not the table row as before).
- **The flow** of a capability is worked out per app that provides it. Its *carriers* are the annotated classes that carry the text.
  Walking `Uses` links backwards from the carriers (breadth first, shortest chain, ties by id) finds the classes that have an upstream
  collaborator: the entry points, and those collaborators are the callers. Walking forwards finds the classes that have a downstream
  collaborator, and those collaborators are what it calls. A class on the way is shown, and the unannotated types between two classes label the call
  (`via A, B`). Collaborators that carry events (ADR030) are drawn dashed.
- **No class dependencies** (a cache built from describe files without `members`): the carriers' own collaborators are still shown, and the page
  says that `--detail members` follows the calls through the code. A capability with nothing calling in or out says that and draws nothing.
- **The diagram is inline svg** written by `SiteSvg` in `Haya.Core`: columns left to right (callers, classes, carriers, classes, callees), no
  script, no external file, so it works from `file://`, follows light and dark through the site's css, and both CLIs write the same bytes. A
  class shows its name, its file in the tooltip; a collaborator shows its technology or system and links to its page when it has one. The same calls
  are also written as a list under the diagram.
- **JSON**: kind `capability` with the capability row and `flows` (`app`, `callGraph`, `nodes`, `edges`); the rows of the `capabilities` document gain a `url`.
- No change to the attributes, the analysers, the describe format or the index.

### Consequences
- A capability reached only through a class with no collaborator on the way shows no callers; declare a `[Collaborator]` or `[User]` on the
  entry point to see it.
- A class on both an incoming and an outgoing chain is drawn once, in its first role (carrier, then incoming, then outgoing).
- Following an outgoing call into the callee app's own matching capability is not done; it needs the link between two apps' responsibilities that the model does not have.
