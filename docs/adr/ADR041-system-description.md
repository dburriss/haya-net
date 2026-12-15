# ADR041: A system can be described: a `[System]` attribute and a `systems` section in the configuration

Date: 2026-12-15  
Status: Accepted  
Author: dburriss  
Builds on: [ADR027](ADR027-app-and-user-attributes.md) (`App` is its own attribute), [ADR020](ADR020-layered-config.md) (layered configuration), [ADR037](ADR037-repository-base-url.md) (a setting is resolved when the descriptors are built)  
Amends: [ADR037](ADR037-repository-base-url.md) (an app with no repository takes its system's before the default)

### Context
A system is only the `System` string on each `[App]` / `app()`. A system you own therefore has no text: `Graph.ofApps` builds its node from a name and metrics, so
every renderer (LikeC4, Mermaid, Backstage, Datadog, the html explorer, the query layer and the site) says "No description" for it. A system you do not own has text
only when a collaborator happens to describe it. Noticed in the LikeC4 export (ADR040), where `Analytics` of the org-explorer example had none.

The static level 1 diagram worked around it by borrowing the description of the first app of the system, which is a description of an app, not of the system.

### Options considered
- **Properties on `[App]`** (`SystemDescription`, `SystemOwner`, `SystemRepository`). Smallest change. But the text would be repeated on every app of the system, so a conflict
  is the normal case rather than the exception, and `[App]` gains the fields of a second entity. Rejected.
- **Configuration only** (a `systems` map). Fits systems you cannot annotate, but the text lives away from the code, and a setting read at render time makes one describe file
  render differently on two machines (the argument of ADR037). Fine as a source if it is resolved when the descriptors are built, so the describe file carries the result.
- **A `[System]` attribute only.** Says it once, next to the code, and travels in the describe file. Cannot describe a system whose code you do not touch.

### Decision
Both sources, an attribute and configuration, feeding one `SystemDescriptor { Name; Description; Owner; Repository }`.

**The attribute.** `[System("Shop", Description = ..., Owner = ..., Repository = ...)]` (TypeScript: `@System({ name, ... })` on a class, or a top-level `system({ name, ... })`)
on any class or an assembly, repeatable. It does not make the class a component and is not tied to an app: a system is solution-wide. It is read by both analysers and
carried as the descriptor case `SystemDecl`. A system with no name is an error.

**The configuration.** A `systems` section of the JSON config files, keyed by system name: `{ "systems": { "Analytics": { "description": "...", "owner": "...", "repository": "org/analytics" } } }`.
System names hold spaces and dots, so they cannot be dotted keys of the fixed table or `HAYA_*` variable names: the section is read from files only. `haya config
set systems.Analytics.description "..."` works; the name is what lies between the first and the last dot. Layering is as for every setting, per system per field (local beats global).

**Precedence, per field.** The attribute wins; configuration fills what the attribute leaves empty. That is not a conflict and gives no warning: configuration is a fallback, as
`repository.default` is. Configuration can also describe a system with no attribute. It is applied in `Partition.appsWith`, where the repository settings are applied, so the
describe file holds the result and both analysers and both CLIs agree.

**Conflicts between declarations** (several attributes, or several describe files) follow `Merge.apps` and `mergeCollaborators`: per field the first non-empty value in source order wins,
and a different non-empty value is a warning (`Conflicting description for system 'Shop': 'a' and 'b'; keeping 'a'`). `SystemDescriptor.merge` does both, and `Merge.apps` applies it.

**A system nobody is in is dropped.** A declaration (attribute) for a system that no app and no collaborator names is a warning and is ignored, since it is most likely a typo. The
configuration is shared by many solutions, so what it says about other systems is ignored quietly.

**Repository precedence for an app** is its own `Repository`, then the repository of its system, then `repository.default` (ADR037 had the first and last). An app's own never loses to its
system's. The system's repository is a slug expanded like any other, and it never reaches a collaborator, whose repository describes another app.

**Describe 0.15.** An optional top-level `systems` array of `{ name, description?, owner?, repository? }`, written once per system and only when there is one, so a file with no described
system differs only by its version. It is solution-wide and read onto the first app of the document (`App.Systems`); the readers (`Graph`, the catalogs) take the systems of all apps, so
where it sits does not matter, and `Merge.apps` joins them across files. Older files are read as having none; an older tool ignores the key. The index is 0.7, as it embeds the describe document.

**Renderers.** `Graph.ofApps` fills the node of an own system from the declaration; for a system that is not ours the declaration wins and a collaborator's text fills what it leaves
empty, so output that relied on collaborator text is unchanged. Everything built on the graph (LikeC4, the html explorer, the query layer and the site) shows it without further code.
The static level 1 diagram and the CRC use the system's description when there is one, else the text it borrowed before. Datadog's `system` entity gets the description and owner.
Backstage gains a `Domain` (what a component's `spec.domain` names) only for a system that has been described, so the catalog of a codebase that describes none is as it was.

### Consequences
- Both CLIs, both analysers and the explorer need nothing else; the Bun CLI reads the same `systems` section through the shared `Config`.
- A system described in the code and in a team's describe file that disagree is a warning, not an error, as for apps.
- Not in scope: tags, tier and lifecycle of a system; they can be added as fields later without a format change beyond a minor version.
