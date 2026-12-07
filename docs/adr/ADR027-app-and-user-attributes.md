# ADR027: `App` replaces `Meta`, several apps per solution, and `User` as a collaborator preset

Date: 2026-12-06  
Status: Accepted  
Author: dburriss  
Builds on: [ADR006](ADR006-multi-app-system-model.md) (the multi-app system model), [ADR007](ADR007-container-diagram-and-app-kind.md) (`AppKind`), [ADR015](ADR015-component-diagram.md) (classes as components), [ADR022](ADR022-graph-uses-key.md) (format versions)

### Context
Three things in the attributes no longer fit what Haya is used for.

- **`Meta` is the application, but it is not called that.** `[assembly: Meta(...)]` says who the application is: name, owner, system,
  technology, kind, lifecycle, tier. Everything else in the model hangs off it. It is also allowed once per assembly, and
  `App.ofDescriptors` takes the first one and ignores any others, so a solution analysed by Haya yields one app per
  project at best, and one app per `describe` document in practice.
- **People are modelled as a flagged collaborator.** `[Collaborator(Kind = AppKind.Person, ...)]` is how a user of an app is
  written today. It carries `System`, `Direction` and `Protocol` that mean nothing for a person, it is easy to miss that the
  field `Description` is the person and `DataDescription` is the arrow, and the person can only be one kind of thing. Users are
  not only people: an AI agent calls an API, and a mobile app is a client that is not worth modelling as an application of its
  own. About fifteen places in `Graph.fs` and `Diagram.fs` test `Kind = Person` to treat these as users.
- **`AppName` is the wrong word.** On `Meta` it is redundant (`Meta(AppName = ...)`). On a collaborator it names an application
  that may be a person, an agent or a client.

Haya is at v0 and in beta, so these can be fixed now, in one breaking change, without aliases.

### Decision
**`App` replaces `Meta`, and there can be several**
- `[App(...)]` (TypeScript: the `@App({...})` decorator) goes on a class, usually the entry point (`Program.cs`, `index.ts`). It carries what
  `Meta` carried. `Meta` is **deprecated, not removed**: `MetaAttribute` and `MetaDefaultsAttribute` stay, marked `[Obsolete]`
  (the message says `Use App`), and so do the TypeScript `meta()` and `defineMeta` (`@deprecated`). They keep their old
  properties (`AppName`) and are analysed as an `App` declared on the assembly, so existing code builds with a warning. They are
  removed in a later version. `MetaDescriptor` becomes `AppDescriptor`.
- The TypeScript `defineApp` still wraps the top-level call only: a wrapped annotation cannot be a class decorator yet.
- A project can still say it in one place: `[assembly: App(...)]` (TypeScript: a top-level `app({...})` call) is the shorthand for
  a project with one app. It is the app of that project.
- **Which app a class belongs to.** A responsibility, collaborator or user belongs to the app declared in its own project
  (C#), or in the nearest enclosing package (TypeScript: the folder of the nearest `package.json`, else `tsconfig.json`). The
  attributes take an explicit `App = "Name"` (TypeScript: `app`) that names an app instead, in the same project or another.
  The rules, in order: the explicit name; the app of the class's own project; the only app of the solution, for a project
  that declares none (a web project with its libraries stays one app, as it is today); and when no app is declared anywhere,
  one app with empty details, as today. A class that cannot be placed is a warning that names the class and the apps, and is
  left out: its project declares several apps and it names none, or its project declares none and the solution has several.
  An explicit name that is not declared is a warning, and the class stays with its project's app.
  (Amended: a class that cannot be placed that way is not left out at once. It belongs to every app whose classes reach it,
  directly or through other such classes or types without an attribute, along the dependencies of ADR018; the classes that
  carry `[App]` and the classes placed by the rules above are where the walk starts, and it stops at a class of another app.
  It is left out, with the warning, only when no app reaches it.) Two apps with the same name
  are an error, whether in one project or two, not a merge: the first is the app. The apps come out ordered by name.
- **Where the rule lives.** In `Haya.Core`, once, so both analysers agree: an analyser reports what each project or package
  holds (`ProjectContent`: an identity and its descriptors; the identity is not a field of the descriptors and is never written
  out) and `Partition.apps` returns the apps, the projects each one owns (used to share the type graph out between the apps) and
  the diagnostics. The explicit name is a field of the responsibility and collaborator descriptors, cleared once the descriptor
  is in its app, and is not written to describe files. A component goes with the app that owns its class, and a dependency on a
  class of another app is dropped (a dependency is within one app, ADR018). The cache keeps one type graph per app.
- **A class of the app.** (Amended: first decided as "not a component".) A class that carries `[App]` is a component of its app
  in the model (`App.Components`, so in `describe --detail members`) even when it carries nothing else, and it is where the walk
  that places the classes naming no app starts. A `[User]` on it still attaches to the app as a whole (it names no class), and, in
  a project with several apps, to the app the class declares. The graph, the diagrams, the CRC document and the cache's types are
  built from responsibilities and collaborators, so the class is not drawn, not a CRC section and not listed by `type ls`:
  an entry point has nothing to say there.
- `Haya.Core` gets what the model already has room for: the descriptor case `Meta` becomes `AppDecl of AppDescriptor` (a case
  named `App` would hide the `App` module), `App.Meta` becomes `App.Info`, and the analysers return a list of `App` per
  solution instead of one. `Graph.fs` already resolves a list of apps, so it changes little.

**`User` is a collaborator preset**
- `[User("Customer")]` is an attribute derived from `CollaboratorAttribute`. A user is an upstream collaborator: whoever or whatever
  uses the app. There is no new relationship in the model. The descriptor stays a `CollaboratorDescriptor`, with a `User` flag
  that is set by `User` and by an attribute derived from it. Consumers ask the descriptor whether it is a user, not whether
  `Kind = Person`.
- **Kinds.** `AppKind` gains `Agent` (an AI agent) and `MobileApp`, next to `Person`. A `User` has `Kind = Person` unless told
  otherwise. The same values are valid on `App`, so a mobile app or an agent that you build is an app of that kind, in a system. As a
  `User` it is an anonymous client with no system. What makes something a user is the flag on the descriptor, not its kind.
- **`Collaborator(Kind = Person)` stays valid and is a user.** The analysers set the flag for it, so it is drawn, graphed and
  left out of the catalogs like a `User`. It says what a collaborator may (a `Direction`, a `System`), so a person that the app
  notifies is still written this way. `User` is the shorter, stricter form for the usual upstream user. `Agent` and `MobileApp` on a
  plain `Collaborator` are applications: only `Person` or `User` makes a user.
- **Where it goes.** On any class. On a screen, it says where the interaction happens, and the class is the component the user
  attaches to. On a class that carries `[App]`, it attaches to the app as a whole.
- **Fields.** `Name` is required (`User(string name)` sets it). The fields are the collaborator's: `Description` is the entity,
  who or what the user is. `DataDescription` is the arrow, what the user sends or does, and it is labelled in the diagrams like
  any collaborator's. `Protocol` and `Technology` apply. `Relationship` applies: `External` is the `Person_Ext`
  style of user, `Internal` a staff user. `Direction` is always upstream and `System` has no meaning for a `User`, so the analysers
  reject both on a `User` (not on a plain `Collaborator` of kind `Person`) with a diagnostic. The arrow text always stays on the collaborator. `User` has no field of its own for it.
- **One node per name.** A user declared on several classes is one node, merged by name (case-insensitive), with one edge per
  declaring class. A different `DataDescription` on each class gives different edges, as for any collaborator. The entity description
  is chosen deterministically: the first non-empty one in source order (file path, then the order of declaration) wins, and the
  declaration on the `[App]` class, which has no class of its own, sorts first. The name is spelt as in that declaration. (A plain
  `Collaborator` of kind `Person` and a `User` are the same to the model, so there is no "User beats a collaborator" rule.) Today `Graph.fs` takes
  whichever the analyser produced first. Two declarations that give different non-empty descriptions are a warning.

**`Name` replaces `AppName`**
- `Name` replaces `AppName` on `App`, `Collaborator`, `User`, their `*Defaults` twins and the descriptors, and `name` replaces
  `appName` in TypeScript and in the `describe` and cache JSON. `Technology` is unchanged: the attributes and the TypeScript
  annotations use `Technology`/`technology`, the descriptors keep `Tech`.
- `Description` and `DataDescription` keep their meaning.

**Rendering**
- C4 and the other diagrams draw a user with the shape of its relationship, as `Person` is drawn today. `Agent` and `MobileApp` have no
  Mermaid C4 shape of their own, so they are drawn as `System` (internal) or `System_Ext` (external) with the kind in the
  description (`[AI agent]`, `[Mobile app]`). The output is plain `System`/`System_Ext` elements, which every Mermaid C4 version
  accepts; it has not been rendered by Mermaid itself in CI.
- The explorer shows the three kinds with their own glyph and colour. The panel of a user lists its edges as Outbound, each with
  the app and, when declared on a class, the class (`CheckoutApi › CheckoutScreen · Views their basket`). The panel of an app or
  class lists its users as Inbound, as for any collaborator.
- Backstage and Datadog leave users out, as they do for people today. `crc` lists them with their kind.
- The graph node kind `person` becomes `user`, because an agent is not a person. `Graph.NodeKind.Person` is renamed to `User`.
- The same rename reaches the ids: `Naming.personId` is `userId`, and the id of a user is `user_<name>` instead of `person_<name>`.
  The query layer's entity kind is `user` and its ids start with `user:`.
- **Formats.** Describe 0.8: `name` for `appName`, `app` for `meta`, a `user` flag on a collaborator, and the new kind values. Graph
  0.7: node kind `user`. Cache: the index format version is raised (0.2), and a cache with another version is refused with a message to rebuild it.
  The describe decoder keeps reading `appName` and `meta` from older documents, so teams that publish describe files need not all move at once; it only
  writes the new keys.

### Consequences
- **Placing by reference, implemented.** `ProjectContent` carries two more things: `AppClasses` (the classes that carry `[App]`,
  by app) and `Uses` (which annotated class reaches which). `Partition.apps` also reads the components' own `Dependencies`. When a
  solution declares several apps the analysers walk the dependencies whatever the depth, so `describe` does not depend on
  `--detail`; the components themselves are still only in the result at `--detail components` and `members`.
- **A breaking change for every user, softened for `Meta`.** `Meta` keeps working, with a deprecation warning. Everything
  else is breaking: `AppName` on `Collaborator` becomes `Name`, and the `describe`
  JSON key `appName` becomes `name`, so documents and tools that read them break. There are no aliases for these, and the
  CHANGELOG says so.
- **A large mechanical change.** There are about 570 mentions of `AppName`/`appName` across 130 files: both analysers, the
  decorators, `Haya.Core`, the cache, the explorer, the Backstage and Datadog mappers, the docs, both examples, the tests and the
  evals' tasks and ground truth. The rename goes first, as its own step, so that its diff has no behaviour change in it.
- **The TypeScript analyser must scope by package.** The C# side has projects. The TypeScript side has no equivalent today, so
  finding "the nearest package" is new analysis. Parity with the .NET side (`bun run parity`) has to cover a second app in each
  example.
- **A downstream person is still expressible**, as a plain `Collaborator` of kind `Person` with `Direction = Downstream`. A `User`
  is always upstream.
- **Where the user rules are checked.** The rules that a `User` has no system, is not downstream and has a name
  are checked by the analyser that knows which attribute a descriptor came from: Roslyn with `UserDeclaration.problems`
  (`Analysis.Diagnostics`), and the TypeScript analyser, whose `@User` refuses `system` and `direction` as unknown options and
  reports a missing name. A plain `Collaborator` of kind `Person` is not checked. The rule that two users do not disagree about
  who they are is checked on the descriptors in `Partition.apps`, so both analysers get it.
- **Examples gain a second app and users of each kind.** `examples/dotnet` and `examples/typescript` get a second app, a
  mobile app user and an agent user, so that the parity check covers them.
- **The explorer's note** for an app known only from a collaborator ("The app has no [Meta] of its own") is reworded for `App`.
- **Not covered:** contacts for an app (a maintainer or an on-call person). A `User` is who uses the app, not who looks after it,
  and `Owner` stays a team name. A JSON schema for the `describe` format is not part of this.

### Alternatives considered
- **A person or contact attribute for maintainers.** It answers a different question. A contact looks after the app, and a user
  uses it. The C4 model has users, not maintainers, and `Owner` already says which team.
- **Users as fields of `App`.** An app has several users, each with its own description, kind and arrow. A list on one attribute
  would have to be parsed from strings, and the same user would be repeated on every app that has it.
- **A new descriptor and a `UserKind` enum for users.** It would be stricter, but it would duplicate the shapes, the merging by
  name and the diagram code that already treat a person as a collaborator, and it could not say that an app you build is an agent
  or a mobile app. One `AppKind` covers both.
- **A `Uses` field on `User` for the arrow.** The arrow text is the collaborator's `DataDescription` everywhere else. A second
  field would mean two places to write it and an output (the explorer only) that disagrees with the diagrams.
- **`User` only on the app class.** It is simpler, but it cannot say where the interaction happens. A screen or a controller is
  often where a user meets the app.
- **Keeping `AppName`, or only renaming it on `App`.** It would leave `User(AppName = "Support Agent")`, which names a thing that is not
  an application, and a second name for the same field on the other attributes.
- **A separate `describe` file per app.** It keeps the model as it is, but the point of this change is that one analysis of a
  solution yields several apps, which `describe`, `diagram` and the cache all consume.
