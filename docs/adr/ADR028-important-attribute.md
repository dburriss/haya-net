# ADR028: `Important` surfaces a class without a CRC card

Date: 2026-12-07  
Status: Accepted  
Author: dburriss  
Builds on: [ADR014](ADR014-components-in-the-explorer-panel.md) (components in the explorer), [ADR015](ADR015-component-diagram.md) (classes as components), [ADR016](ADR016-diagram-detail.md) (`--detail`), [ADR022](ADR022-graph-uses-key.md) (format versions), [ADR027](ADR027-app-and-user-attributes.md) (placing classes in apps)

### Context
A class is a component of its app, so it shows up in the explorer, the component diagram and the query index, only when it carries
`[Responsibility]` or `[Collaborator]`. Some classes matter to someone reading the architecture without having a responsibility
in the CRC sense or a collaborator: a pricing rules engine, a retry policy, the one place a legacy format is parsed. The only way
to surface one today is a `[Responsibility]` with a made-up sentence, which then lands in the CRC document as if it were a use case.

What is wanted is a way to say "this class is worth seeing, and this is why" in one line, without writing a card.

### Decision
**A new attribute, `Important`**
- `[Important(Description = "why")]` (C#, named properties like `[Responsibility]`) and `@Important({ description, app? })` (TypeScript, from
  `@haya/annotations`) go on a class or struct. It is not repeatable: one reason per class (`AllowMultiple = false`).
- **Properties.** `Description` is required, the reason the class matters. `App` (TypeScript: `app`) names the app the class
  belongs to, with the placement rules of `Responsibility` and `Collaborator` (ADR027): the explicit name, the project's own app, the
  only app of the solution, and otherwise the apps whose classes reach it. A class that cannot be placed is the same warning and is
  left out.
- **Custom attributes.** `ImportantDefaultsAttribute` (C#) and `defineImportant` (TypeScript) work as the twins for
  `Responsibility`: derive from `ImportantAttribute` (C#) or wrap with `defineImportant` (TypeScript) to bake in defaults.
- **The name.** `Important` says what it is for, and is plain English. The others were rejected: `Key` collides with Entity
  Framework's `KeyAttribute` (a using for both makes `[Key]` ambiguous); `Track` implies runtime telemetry, which Haya does not
  do; `Scan` is ambiguous (what scans, and for what?); `Hayalight` is a pun that explains nothing; `Component` is C4 jargon, and
  the public names avoid it (a class is a component in the model, but the user writes about what matters, not about the model).

**What it does**
- The class is a **component** of its app, the same as a class with a responsibility: it is in `App.Components`, in the explorer
  and in the Mermaid component diagram. It is shown at the **same detail** as any other class: `--detail components` and
  `members`, and not at `systems` or `apps`. There is no special gating (ADR016).
- The **explorer** shows the description in the class's panel, under Important, and next to the class in the app's Components list.
  The Mermaid C4 component (level 3) description of the class is its responsibilities followed by its important description, joined by `; `.
- The **CRC document** gets a separate table, "Noteworthy components", with the columns Component and Description, after the
  Responsibilities and Collaborators tables. It is written only for an app that has any, so every existing document is unchanged.
- The **cache index** includes it, so `type ls` and `find` list the class. Its summary falls back to the important description when
  it has no responsibility, and the entity carries an `important` flag, as it carries `annotated` (shown as `important: yes`).
- **Backstage and Datadog leave it out.** Neither catalog has an entity for a class, and a component of a Backstage entity would
  be a model invention. This is a deliberate deferral, not a statement that it never belongs there (see Consequences).

**Formats**
- **Describe 0.9.** An app may have an `importants` array of `{ description, componentName, componentSource }`, written only when
  it is not empty. A document without the key reads as none, so 0.8 and older files load unchanged.
- **Graph 0.8.** A component may have an `important` array of strings (the descriptions), left out when empty.
- **Cache index 0.3.** The index has to carry the descriptions and the flag, so its version is raised and a cache with another
  version is refused with a message to rebuild it (`haya cache build`), as in ADR027.

### Consequences
- **Additive.** Nothing is renamed or removed. A codebase without `Important` produces the same CRC, diagrams, Backstage and
  Datadog output as before; only the version numbers in `describe` and the graph change, and an existing `.haya/cache` has to be rebuilt.
- **A class is in the CRC under two sections** if it has both a responsibility and an `Important`: the card for the first and a row
  in the Noteworthy components table for the second. That is allowed, though usually one of them says enough.
- **Both analysers read it** (Roslyn and the TypeScript compiler API), and it is in the monorepo example, so `bun run parity`
  covers it.
- **Backstage and Datadog** can pick it up later (for example as a description line or a tag) without changing the model.
- **A class that is annotated only with `Important`** is an annotated class for placement: it is walked through and placed by
  reachability like any other, and an `[App]` class that also carries it is still the start of that walk.

### Alternatives considered
- **A `Description` on `Responsibility` that leaves out the CRC.** It overloads one attribute with two meanings, and the CRC
  document would need a flag to tell them apart.
- **`Important` only in the explorer.** It would not reach the diagram, the CRC or the query layer, and the point is that the
  same class is findable everywhere.
- **Gating it behind its own `--detail` level.** A class is a class: it appears where classes appear. A separate level would make
  the same class visible at one level and not at another for no reason a reader can see.
- **Putting it in the Responsibilities table.** It is not a responsibility, and a card with a made-up one is what this avoids.
