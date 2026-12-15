# Attributes

C#: `[Attr(Prop = ...)]` from package `Haya`, named arguments only. TypeScript: `@Attr({ prop: ... })` from
`@haya/annotations` (camelCase, static values only). Full reference: `docs/reference/attributes.md`.
Use only the names below; a wrong one is an error naming the file and line.

| Attribute | Use it for | Properties | Look for in the code |
| --- | --- | --- | --- |
| `App` | One per application | `Name`, `System`, `Description`, `Technology`, `Kind`, `Owner`, `Repository`, `Tier`, `Lifecycle`, `Tags` | `Program.cs`, `index.ts`, one per deployable (API, worker, web app, broker) |
| `System` | What a system is as a whole, once per system you own; repeatable | name (required, first argument; TS `name`), `Description`, `Owner`, `Repository` | The entry point of one of its apps (any class or the assembly); not a component, not tied to an app |
| `Responsibility` | A use case or capability, repeatable | `Description`, `App`, `Tags` | Handlers, use cases, controllers, services named after a verb or feature |
| `Collaborator` | Another app/system this one talks to | `Name`, `System`, `Description`, `Direction`, `Interaction`, `Relationship`, `Protocol`, `DataDescription`, `Technology` (theirs), `Kind`, `Owner`, `Repository`, `Responsibilities`, `App` | HTTP/gRPC clients, queue publishers and consumers, DB or SDK wrappers |
| `User` | Who uses the app | name (required, first argument), `Kind`, `Description`, `DataDescription`, `Relationship`, `Protocol`, `Responsibilities`, `App` | Controllers, endpoints, screens, MCP tools: where outside callers enter |
| `Important` | A class worth finding, once per class | `Description` (why it matters), `Responsibilities`, `App` | Pricing rules, retry policy, the one place a legacy format is parsed |

Enums: `AppKind` = `Service`, `WebApp`, `Api`, `Worker`, `Database`, `Queue`, `Person`, `Agent`, `MobileApp` (also
the type of `Kind` on `User` and `Collaborator`; there is no `UserKind`). `Direction` = `Upstream`, `Downstream`.
`Relationship` = `Owned`, `Shared`, `Internal`, `External`.

TypeScript: `@App({ name: "PaymentsApi", system: "Payments", kind: AppKind.Api })` on a class (an empty marker class
is fine when there is no entry point), `@User("Customer", { relationship: Relationship.External })`. A package is the
nearest `package.json`, so a worker in its own `package.json` folder needs its own `app()` or `@App`.
C#: `[User("Customer")]` takes the name positionally; `Collaborator` needs `Name = "..."`.

## What the properties change

- `Tier` / `Lifecycle` are free text (`"1"`, `"production"`, `"experimental"`), not validated; they go to Datadog and the
  explorer filters. `Owner` is a team name; it drives the "teams" lines of `impact`.
- On a `Collaborator`, `Technology`, `Owner`, `Repository` and `Kind` describe **the other side**, not this app.
- `Kind` on a collaborator or user says what it is (`Agent`, `MobileApp`, `Person`, `Api`, ...); `Relationship` says
  where it sits. `External` plus a `Person` is drawn outside the boundary as a person.
- `Direction` and `Interaction` change what `impact` finds: a `Downstream` collaborator is a dependency;
  `Publishes`/`Consumes` is only followed with `--through-events`.

```csharp
[System("Payments", Description = "Takes payments for orders and keeps the ledger", Owner = "Ordering Team", Repository = "org/payments")]
[assembly: App(Name = "PaymentsApi", System = "Payments", Kind = AppKind.Api, Technology = ".NET / ASP.NET Core",
    Description = "Takes card payments", Owner = "Ordering Team", Tier = "1", Lifecycle = "production")]

[User("Customer", Relationship = Relationship.External, DataDescription = "Pays for an order")]
[User("Support Agent", Kind = AppKind.Agent, Protocol = "MCP", DataDescription = "Refunds an order")]
[Collaborator(Name = "Visa", System = "VISA", Relationship = Relationship.External, Direction = Direction.Downstream,
    DataDescription = "Process payment")]
[Collaborator(Name = "Payment Events", System = "Payments", Interaction = Interaction.Publishes, DataDescription = "PaymentCompleted")]
public class PaymentsController { }
```

## Responsibilities on a link

`Responsibilities = ["Takes payment"]` (TS `responsibilities: [...]`) is optional on `Collaborator`, `User` and `Important`. It is what
ties a call to a **capability** (a `Responsibility` of an app), so that the collaborators that *trigger* a feature and those *downstream*
of it join up into one flow. That flow is drawn in the LikeC4 sequence views (one per capability) and in the diagram on each
capability page of the site. Entries are responsibility texts (trim, case-insensitive), so they must match a `Responsibility` text.

- **Downstream** (this app calls it): the responsibilities **of the called app or system** that the call uses. Any non-empty list draws
  the call, and the flow continues into the classes of the called app that carry those responsibilities.
- **Upstream** and `User` (it calls this app): the responsibilities **of this app** that the call triggers. It is drawn only on the
  capability pages whose capability is in its list.
- **No list:** the collaborator is not in any capability flow (it stays in the CRC and diagrams). So set it on every `User` and
  `Collaborator` whose call belongs to a feature.
- `Important`: noteworthy for those capabilities; listed on the page, no flow step.
- A name no app has is a warning.

Example, in Checkout: a customer starts its `Places order` responsibility, which calls the `Takes payment` responsibility of Payments:

```csharp
[User("Customer", Responsibilities = ["Places order"])]                          // trigger: Checkout's responsibility
[Collaborator(Name = "Payments", System = "Payments", Direction = Direction.Downstream,
    Responsibilities = ["Takes payment"])]                                      // downstream: Payments' responsibility
```

## Rules

- `[assembly: App(...)]` (TS: `app({...})`) in a project with one app; `[App]` on a class when it holds several. Then
  every annotated class in that project, `User`s included, names its app with `App = "Name"`, or it is left out
  with a warning.
- A class used by two apps carries one `Responsibility` per app, each with its own `App =`.
- `System` groups apps; keep names stable, they link apps together. Unset on a collaborator, it is the system of the app
  of that name when the analysis holds one, else this app's own system (an app in another repository is expected, so a
  separate service then looks like part of it, and a misspelt name makes a new node and no warning). A collaborator that names
  another app (or a broker) repeats that app's `System`; one that is clearly another service or vendor gets its own name as `System`
  (a modelling choice, not an invented fact). It then shows as a system, so ask `system impact Visa`, not `app impact Visa`.
- `[System]` is how the owner of a system defines it: its own `Description`, `Owner` and a default `Repository`, said once instead
  of on every app. Its name must match the `System` the apps use (ignored case); a name no app or collaborator uses is a warning and
  is ignored, so a typo shows. TypeScript: `@System({ name: "Payments", description: "..." })` on a class, or a top-level `system({...})`.
  - Precedence: a system's own `Description` always wins over text borrowed from an app or a collaborator. Only when a system is
    not described does a renderer fall back to an app's or collaborator's description, so describe the systems you own.
  - A `[System]` for a system you do not own (Visa, another team's service) is rarely right: its owner says what it is. The
    collaborator's `Description` then fills it in, and the first non-empty one wins. Do not invent an `Owner` for it.
  - Several `[System]` for one name: the first non-empty value of each property wins and a different one is a warning, so say it once.
  - An app's own `Repository` beats the system's, which beats `repository.default` in the config. A `systems` section in the config
    (`haya config set systems.Payments.description "..."`) fills what the attribute leaves empty, for systems whose code you do not
    touch. As with every other property, set `Owner` and `Repository` only when the code or docs name them.
- `Direction`: `Upstream` calls this app, `Downstream` is called by it. Impact follows "needs" edges, so a
  `Downstream` collaborator is a dependency: if it goes down, this app is affected.
- `Relationship` says whether the other side is inside our organisation. A different `System` name never makes a link `External`.
  - `Owned`: this team owns it.
  - `Shared`: owned jointly with other teams. Drawn like `Owned`, with no distinct shape.
  - `Internal` (the default when unset): inside our organisation, even when another team or domain owns it and even when its
    `System` differs from this app's. Drawn inside the enterprise boundary.
  - `External`: another organisation (vendor, SaaS, third party). Drawn outside the boundary as an external system.
  - Decide: does our organisation own or operate it? Yes: `Internal` (or `Owned`). A vendor or third party: `External`.
  - `Internal`: `[Collaborator(Name = "Billing API", System = "Finance", Relationship = Relationship.Internal)]`, another
    domain's service. `External`: `[Collaborator(Name = "Stripe", System = "Stripe", Relationship = Relationship.External)]`,
    a third-party payment provider.
  - For a collaborator in another `System`, use `Internal` or `External`, not `Owned`/`Shared`: only those two get a node in the
    C4 system context diagram (verified with `haya diagram -d systems`; `Owned`/`Shared` leave a link with no node).
- Events: mark every link that carries events with `Interaction` (TypeScript `interaction: Interaction.Publishes`):
  `Interaction.Publishes` on the class that publishes, `Interaction.Consumes` on the class that consumes. Both name the **same**
  `Name` and `System` for the broker, topic, queue or app the events go through. The broker needs no `[App]` and no
  `Kind = AppKind.Queue`: a `Collaborator` on each side is enough. `Publishes` implies `Downstream` and `Consumes` implies
  `Upstream`, so leave `Direction` out (a contradicting one is an error). A `User` takes no `Interaction`. Leave it unset for an
  ordinary call. Then `app impact <publisher> --through-events` lists the consumers (and what depends on them) as affected,
  with the broker named as the way through. Without `Interaction` the link is a plain dependency, and `--through-events`
  prints a note saying how many queue links it met without one. Check with `app uses <consumer>` (lists the broker) and
  `app used-by <broker>` (lists publishers and consumers).
- Every attribute takes `Tags` (searchable in the explorer).

## Judgement

`Important` marks a class that is *only* worth finding for its rule or decision. A class that already carries a `Collaborator` or
`Responsibility` is already findable, so do not add `Important` to it: it just repeats what the card shows. If a class has both a
rule worth flagging and a collaborator or responsibility, keep the `Collaborator`/`Responsibility` and drop the `Important`.

Annotate the few classes that carry meaning, a handful per app. Describe intent ("Handles refunds"), not the
class name. Do not annotate every class; that recreates the class diagram Haya is meant to avoid.
