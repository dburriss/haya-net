# ADR040: A `likec4` command exports the graph as LikeC4 DSL

Date: 2026-12-15  
Status: Accepted  
Author: dburriss  
Amended by: [ADR041](ADR041-system-description.md) (a described system's text is the element's `summary` and its view's `description`)  
Builds on: [ADR001](ADR001-separate-commands-per-format.md) (one command per format), [ADR039](ADR039-describe-carries-system-metrics.md) (the graph the export reads)

### Context
[LikeC4](https://likec4.dev/dsl/specification/) is a text-first architecture modelling tool: a `.c4` file holds a `specification` (element kinds, tags, relationship kinds),
a `model` (elements, nested, with relationships) and `views`. Teams that use it want the systems, apps, users and relationships Haya already derives from the annotations,
without writing them twice. `Graph.ofApps` already resolves exactly that, for both stacks.

### Options
- **(a) A `-f likec4` format of `diagram`.** Fewer commands. But `diagram` is Mermaid or html, a picture; LikeC4 is a model with its own files and layout choice, and ADR001 split commands by output for this reason.
- **(b) A separate `likec4` command** that renders the resolved graph. One more command to document, as ADR001 accepted.

Layout:
- **One file** is the simplest to commit and open. **Three files** (`specification.c4`, `model.c4`, `views.c4`) suit teams that hand-edit views beside the generated model. Offer both; single is the default.

System filter, for a model too big to look at:
- **Only the system and its apps.** Loses what it talks to, which is most of what a view of a system is for.
- **The system, its apps, and the elements directly connected to them by an edge** (neighbours appear inside their own system, without that system's other apps). One hop, enough context, small.
- **Reuse the explore commands' name resolution** (`Resolve.fs`). That needs the index; this command reads the graph straight from the analysis, so a plain match on the system is enough.

### Decision
**(b)**: `haya likec4 [-o <path>] [--layout single|split] [--system <name>] <inputs>`, in `Haya.Core` (`LikeC4.fs`) so C# and TypeScript give identical output.

- **Content.** Systems with their apps nested inside, users at the top level, relationships with a title and technology. An element has its tags, `summary` (description), `description` (the
  responsibilities as a markdown list), `technology`, `link` (when the repository is a URL) and `metadata` (`owner`, `repository`, `tier`, `lifecycle`). The `specification` holds only the kinds, tags and
  relationship kinds in use. App kinds map to element kinds; `database`, `queue`, `webapp`, `mobileapp` and `person`/`agent` get a shape. Publish and consume edges are the relationship kinds `publishes` and `consumes`.
  The views are `index` (`include *`) plus `view <system>_view of <system>` for each own system, or the one filtered system. (Amended by ADR041: when the system has a description it is also the view's `description`, since a view's card shows that and not the element's `summary`.)
- **Layout.** `--layout single` (default) writes one file, `./model.c4`. `--layout split` writes the three files into a folder, `./likec4`. `-o` is a file or that folder; `output.path` applies as for the other commands.
- **System filter.** `--system` takes a system name or id, matched case-insensitively, and keeps the system, its apps and the elements one edge away, each inside its own system. An unknown name is an error that lists the known systems.
- **Ids** come from the graph's ids (the Mermaid ones), so they are the same as in the diagrams. A word LikeC4 reads as syntax (`model`, `view`, `title`, ...) or a leading digit gets an underscore. An app nested in a system uses a
  short local name, its own name, unique within the parent (`_2`, `_3` on a collision), and is referred to as `system.app`.
- **Not exported: classes and members.** LikeC4 elements are architecture, not code. This is a gap against `diagram -d components`; the CRC and the explorer still show them.

### Consequences
- LikeC4 users get a generated model from the annotations; they edit the code, not the file (the file says so in its header).
- One more command, in the CLI tree, the C# tool and the Bun CLI, and the parity check covers it.
- The `--system` filter is its own small function over the graph, not the index machinery; a name the explore commands accept (an alias, a completion) is not necessarily accepted here.
- Classes, members and code metrics are absent from the export. A later version could add them as nested elements or metadata if there is demand.
