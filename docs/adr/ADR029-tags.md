# ADR029: `Tags` label classes and apps, and are searchable

Date: 2026-12-07  
Status: Accepted  
Author: dburriss  
Builds on: [ADR014](ADR014-components-in-the-explorer-panel.md) (components in the explorer), [ADR024](ADR024-query-cli-grammar.md) (query filters), [ADR027](ADR027-app-and-user-attributes.md) (apps and users), [ADR028](ADR028-important-attribute.md) (`Important`)

### Context
Owner, lifecycle and tier say who an app belongs to and how critical it is, but not what it is *about*: `pci`, `payments`, `legacy`,
`pii`. People want to put such a label on the things they annotate and find everything that has it, in the html explorer first.

### Decision
**A `Tags` property on every attribute**
- `Tags` goes on `App`, `Responsibility`, `Important`, `Collaborator` and `User` (and the `*Defaults` of custom attributes). C#: an array,
  `Tags = new[] { "pci" }`. TypeScript: `tags: ["pci"]`, an array literal of static strings (anything else is an analyser error, as for
  every option). `Meta` (obsolete) gets none.
- **Normalised** in `Haya.Core` (`Tags.normalise`) so both analysers agree: trimmed, lowercased, empty ones dropped, duplicates removed,
  sorted (ordinal). A tag may contain any character; Backstage's stricter rules are applied on export.
- **What a tag belongs to.** On `Responsibility`, `Important`, `Collaborator` and `User` it is a tag of the **class**, and a class has
  the union over its attributes. On `App` it is a tag of the **app**. An app's tags are not inherited by its classes, so a search for a
  tag finds the app that declares it and the classes that declare it, each on its own. A tag on a collaborator describes the declaring
  class, not the collaborator or the arrow to it.
- A custom attribute's `*Defaults` can bake in tags; a usage site that writes `Tags` replaces them (it does not add to them).
- Merging two declarations of one app (same system and name) unions their tags.

**Formats**
- Describe 0.10: an optional `tags` array on the app block and on each responsibility, important and collaborator, left out when empty
  and read as none when missing. Graph 0.9: an optional `tags` on an app node and on a component.
- The query index (`Entity.Tags`) takes them from the graph, so no new cache field is needed beyond the graph's; a cache built before is
  rebuilt as usual.

**Where tags show up**
- **Explorer.** The search matches a tag like any other text (below a name match), and `#pci` or `tag:pci` looks only at tags, over apps
  *and* classes. A result that matched on a tag shows it. The panel of an app or class shows its tags as chips, and clicking a chip runs
  that search. There are no filter buttons: a button per tag does not scale, and a filter dropdown can be its own change.
- **CLI and MCP.** `--tag` (MCP: `tag`) filters `ls` and `find` on apps and types. Like the other filters, a repeated `--tag` matches any
  of its values, and it combines with other filters by AND. It is an error on `system` and `owner`, which have no tags. `find` also
  ranks on tags as part of an entity's text.
- **Backstage and Datadog.** An app's tags are written as `metadata.tags`; classes are not catalog entities. Backstage's rules (lowercase
  letters, digits, `:`, `+`, `#`, groups joined by single `-`, at most 63 characters) are applied by rewriting: whitespace and `_` become
  `-`, other characters are dropped, and a tag with nothing left is left out. There is no warning, since the catalog generators have no
  channel for one. Datadog's schema takes any string.
- Not in the CRC, the Mermaid diagrams or the describe `--detail` levels.

### Consequences
- Adding a field to the descriptor records breaks every place that builds one, which is why a lot of tests changed.
- A tag is plain text: nothing checks it against a list. A team that wants a fixed vocabulary needs a custom attribute with a constrained
  value, or a review rule.
- `find` without a search engine (the fallback scorer in `Query.score`) does not look at tags; the BM25 text the command normally uses does.
