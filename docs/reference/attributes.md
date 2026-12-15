# Attributes and annotations reference

Haya has six annotations. In C# they are attributes from the `Haya` package; in TypeScript they are
`@Responsibility`, `@Important`, `@Collaborator`, `@User`, `@App` (or `app()`) and `@System` (or `system()`) from `@haya/annotations`. TypeScript option names are the camelCase
form of the C# property names (`Technology` becomes `technology`).

| | C# | TypeScript |
| --- | --- | --- |
| App | `[App(...)]` on a class, once per application; or `[assembly: App(...)]` for a project with one | `@App({...})` class decorator, once per application; or `app({...})`, a top-level call, for a package with one |
| System | `[System("name", ...)]` on a class, struct or assembly, repeatable | `@System({...})` class decorator, or `system({...})`, a top-level call, repeatable |
| Responsibility | `[Responsibility(...)]` on a class or struct, repeatable | `@Responsibility({...})` class decorator, repeatable |
| Important | `[Important(Description = "why")]` on a class or struct, once per class | `@Important({...})` class decorator, once per class |
| Collaborator | `[Collaborator(...)]` on a class or struct, repeatable | `@Collaborator({...})` class decorator, repeatable |
| User | `[User("name", ...)]` on a class or struct, repeatable | `@User("name", {...})` class decorator, repeatable |

TypeScript values must be static: string literals, template literals without substitutions, and `Direction.*`, `Interaction.*`,
`Relationship.*` and `AppKind.*` members. Anything else is an error with file and line. The C# analyser reads named
arguments only.

## App

An application: who it is and what it is for. Put it on the application's entry point class (`Program.cs`, `index.ts`). A
solution can hold several applications, one per project, and a project can hold several too. [Which application a class
belongs to](#which-application-a-class-belongs-to) is worked out from where it is.

> **Deprecated: `Meta`.** `Meta` was renamed to `App`, and its `AppName` property to `Name` ([ADR027](../adr/ADR027-app-and-user-attributes.md)).
> `[assembly: Meta(AppName = ...)]` (TypeScript: `meta({ appName: ... })`, `defineMeta`) still works and means the same as
> `App`, but the C# compiler warns that it is obsolete. It will be removed in a later version.

| Property | Required (TS) | Description |
| --- | --- | --- |
| `Name` | yes | Name of the application. |
| `Description` | | What the application does. |
| `System` | | The system the application belongs to. |
| `Repository` | | VCS repository of the codebase. |
| `Owner` | | Owner of the application (a team). |
| `Technology` | | What it is built with, e.g. `.NET 10 / ASP.NET Core`. Shown in the container diagram. |
| `Kind` | | An `AppKind`. Picks the shape in diagrams. Unset is a generic application. |
| `Lifecycle` | | Lifecycle stage, e.g. `production` or `experimental`. Written to the Datadog entity; not validated. |
| `Tier` | | Criticality tier, e.g. `1`. Written to the Datadog entity; not validated. |
| `Tags` | | Free-form labels, e.g. `new[] { "pci", "payments" }` (TypeScript `tags: ["pci", "payments"]`). See [Tags](#tags). |

| `AppKind` | Meaning |
| --- | --- |
| `Service` | A backend service |
| `WebApp` | A web application or single page app that users interact with |
| `Api` | An API that other applications call |
| `Worker` | A background worker or job that does not serve requests |
| `Database` | A data store |
| `Queue` | A message queue or broker |
| `Person` | A person who uses the application. The default kind of a [user](#user). |
| `Agent` | An AI agent. As a [user](#user) it is an agent that calls the application; as an app it is an agent you build. |
| `MobileApp` | A mobile app. As a [user](#user) it is a client of the application with no system of its own; as an app it is one you build. |

```csharp
[assembly: App(Name = "CheckoutApi", Description = "Handles payment for a cart", System = "HayaEcomm",
    Repository = "dburriss/haya-net", Technology = ".NET 10 / ASP.NET Core", Kind = AppKind.Api,
    Lifecycle = "production", Tier = "1")]
```

```ts
app({ name: "CheckoutApi", description: "Handles payment for a cart", system: "HayaEcomm",
       technology: "Bun / TypeScript", kind: AppKind.Api, lifecycle: "production", tier: "1" });
```

On a class, in either language:

```csharp
[App(Name = "PaymentsApi", System = "Ordering", Kind = AppKind.Api)]
public class PaymentsApi;
```

```ts
@App({ name: "PaymentsApi", system: "Ordering", kind: AppKind.Api })
export class PaymentsApi {}
```

A class that carries `[App]` is a class of its application, even when it carries nothing else: it is in the application's
`components` in `describe --detail members`, and it is where Haya starts when it works out which application the classes
that name none belong to (see below). It is not drawn in the diagrams or listed by `haya type ls`, which show the classes that
have a responsibility or a collaborator, and it is not a CRC section. The
assembly-level form (and the top-level `app()` call) is the shorthand for a project with one application; it is the app of
that project, and `app()` can be called once per package.

### Which application a class belongs to

A responsibility, important class or collaborator belongs to the application declared in its own project (C#: the assembly; TypeScript: the
nearest folder with a `package.json`, else a `tsconfig.json`). The rules, in order:

1. **An explicit `App`** on the attribute (TypeScript: `app`) names the application, in this project or another:
   `[Responsibility(Description = "...", App = "ReceiptWorker")]`. A name that is not declared is a warning, and the class stays
   with its project's application.
2. **The project's own application**, when it declares one.
3. **The only application of the solution**, when the project declares none and the solution has exactly one. This keeps a web
   project with its libraries one application.
4. **No application at all**: when none is declared anywhere, everything is one application with no details.

5. **Reached by an application's classes.** A class that none of the rules above can place (its project declares several
   applications, or declares none while the solution has several, and it names none) belongs to every application whose classes
   reach it: directly, or through other such classes, or through types that carry no attribute. The classes that carry `[App]`,
   and those placed by rules 1 to 3, are where the walk starts, and it stops at a class of another application. A class that two
   applications reach belongs to both. Only classes that carry an attribute are placed this way: a type without one is not an
   entity and is only walked through.

A class that nothing reaches is a warning that names the class and the choices, and is left out. Two applications with the same name are an
error. The applications are listed ordered by name.

For a project that holds several applications, see [Document several apps in one project](../how-to/document-several-apps-in-one-project.md)
and the [monorepo example](../../examples/monorepo).

## System

What a system is as a whole ([ADR041](../adr/ADR041-system-description.md)). An application names its system with `System` on `App`; this gives that
system a description, an owner and a repository, so it is not repeated on every app and renderers have text for it instead of "No description". Put it
on any class (the entry point of one of its apps is a good place) or on an assembly. It does not make the class a component and does not belong to an app.

```csharp
[System("Shop", Description = "The web shop: browsing, checkout, fulfilment and support", Owner = "Shop Team", Repository = "org/shop")]
```

```ts
@System({ name: "Shop", description: "The web shop", owner: "Shop Team", repository: "org/shop" })
```

| Property | Required (TS) | Description |
| --- | --- | --- |
| `Name` (the constructor argument in C#) | yes | The system, as the applications name it with `System`. Compared ignoring case. |
| `Description` | | What the system is for. |
| `Owner` | | The team responsible for the system. |
| `Repository` | | VCS repository of the system, a slug (`org/shop`) or a URL. An application of the system that names none has this one; an app's own always wins. |

A system can also be described in the `systems` section of the [configuration](configuration.md#systems): the attribute wins per field and the
configuration fills what it leaves empty. Say it once: the first non-empty value of each property wins across the declarations, and a different one
elsewhere is a warning. A declaration for a system that no application or collaborator names is a warning and is ignored.

## Responsibility

A use case, feature or capability of the application.

| Property | Required (TS) | Description |
| --- | --- | --- |
| `Description` | yes | What the responsibility is. |
| `Tags` | | Free-form labels, e.g. `new[] { "pci", "payments" }` (TypeScript `tags: ["pci", "payments"]`). See [Tags](#tags). |
| `App` | | the application of its project | The application this class belongs to: see [which application a class belongs to](#which-application-a-class-belongs-to). |

```csharp
[Responsibility(Description = "Handles order processing")]
public class CreditCardPaymentUsecase { }
```

## Important

A class worth seeing, with the reason, without writing a CRC card. Use it for a class that is not a use case or an
interaction with another application, but that someone reading the architecture should find: a pricing rules engine, a retry
policy, the one place a legacy format is parsed. It can be used once per class.

| Property | Required (TS) | Default | Description |
| --- | --- | --- | --- |
| `Description` | yes | | Why the class is important. C#: `Description = "..."`. |
| `Responsibilities` | | none | Capabilities (responsibility texts, trimmed and case-insensitive) the class is noteworthy for. Stored and shown on the capability page, in the explorer and in `show`; it creates no edge or flow step. See [Responsibilities on a link](#responsibilities-on-a-link). |
| `Tags` | | none | Free-form labels. See [Tags](#tags). |
| `App` | | the application of its project | The application this class belongs to: see [which application a class belongs to](#which-application-a-class-belongs-to). |

```csharp
[Important(Description = "Applies the discount and tax rules to a basket")]
public class PricingRules { }
```

```ts
@Important({ description: "Applies the discount and tax rules to a basket" })
export class PricingRules {}
```

- **A component.** The class is a component of its application, like a class with a responsibility. It is drawn where classes
  are: in the explorer and in the C4 component diagram at `--detail components` and `members`, and listed by `haya type ls` and
  `find`. It is not shown at `systems` or `apps`.
- **Where the description shows.** In the explorer, in the class's panel and in the application's list of components. In the
  component diagram, as the class's description when it has no responsibility. In `describe`, as `importants` of the application.
- **CRC.** The CRC document lists the class under a separate "Noteworthy components" table (Component, Description) after the
  Responsibilities and Collaborators tables. The table is written only for an application that has any.
- **Not in Backstage or Datadog.** Neither catalog has an entity for a class, so the output of `backstage` and `datadog` is the same
  with or without it.
- **Placement** follows the rules for [which application a class belongs to](#which-application-a-class-belongs-to).

See [ADR028](../adr/ADR028-important-attribute.md).

## Tags

Every attribute takes `Tags`: free-form labels you can search for in the html explorer and filter on with `--tag`
([ADR029](../adr/ADR029-tags.md)). In C# it is an array (`Tags = new[] { "pci", "payments" }`, or `["pci", "payments"]` in C# 12); in TypeScript an
array literal of strings (`tags: ["pci", "payments"]`), which must be static like every option.

- Tags are trimmed and lowercased, empty ones are dropped, and the rest are sorted without duplicates, so `" PCI "` and `"pci"` are one tag.
- A tag on `Responsibility`, `Important`, `Collaborator` or `User` belongs to the **class**: a class has the tags of all its attributes.
  A tag on `App` belongs to the **application**. An application's tags are not passed on to its classes.
- A custom attribute can bake in `Tags` with its `*Defaults` attribute; tags written at the usage site replace them.
- Backstage and Datadog get an application's tags as `metadata.tags`. For Backstage they are made to fit its rules (lowercase letters, digits, `:`, `+`, `#`,
  with single `-` between groups, at most 63 characters): spaces and `_` become `-`, other characters are dropped.

## Collaborator

Another application or system this application interacts with.

| Property | Required (TS) | Default | Description |
| --- | --- | --- | --- |
| `Name` | yes | | Name of the collaborator application. |
| `System` | | see below | System the collaborator belongs to. Unset, it is the system of the app of that name when one exists in the analysis (the owning app's own system first, else the only one elsewhere), otherwise the owning app's system: an app in another repository is a node of your system until its own declaration is merged in. `External` relationships go to `External`. |
| `Description` | | | What the collaborator does. |
| `Direction` | | `Downstream` | See below. |
| `Interaction` | | unspecified | `Publishes` or `Consumes` when the link carries events, see [`Interaction`](#interaction). Not for a `User`. |
| `Relationship` | | `Internal` | See below. |
| `Kind` | | unspecified | An `AppKind` saying what the collaborator is. `Person` makes it a user, as [`User`](#user) does, but it keeps what a collaborator may say (a `Direction`, a `System`); `User` is the shorter and stricter form. `Agent` and `MobileApp` here are applications, not users. |
| `Technology` | | | Technology of the **collaborator** (contrast `App.Technology`, which is this application's). |
| `Protocol` | | C#: `"HTTPS"` attribute default, but an unset value is analysed as `""` | How the two communicate, e.g. `HTTPS`, `MQTT`. |
| `DataDescription` | | | The data exchanged. |
| `Repository` | | | VCS repository of the collaborator. |
| `Owner` | | | Owner of the collaborator. |
| `Responsibilities` | | none | Responsibilities, by text (trimmed, case-insensitive), that the link uses (`Downstream`) or serves (`Upstream`). See [Responsibilities on a link](#responsibilities-on-a-link). |
| `Tags` | | none | Free-form labels. See [Tags](#tags). |
| `App` | | the application of its project | The application this class belongs to: see [which application a class belongs to](#which-application-a-class-belongs-to). |

```csharp
[Collaborator(Name = "Shipping Service", System = "Shipping", Relationship = Relationship.Internal,
    Direction = Direction.Downstream, Description = "Handles shipping of orders", DataDescription = "Ship order")]
public class ShippingService { }
```

### Responsibilities on a link

`Responsibilities` (C#: `Responsibilities = ["Takes payment"]`, TypeScript: `responsibilities: ["Takes payment"]`) is optional on `Collaborator`, `User`
and `Important`. Each entry is the text of a responsibility, matched like a capability: trimmed and case-insensitive. It links a call to the capabilities it
belongs to on a [capability page](site.md) ([ADR045](../adr/ADR045-collaborator-responsibilities.md)): a collaborator that names no
responsibility is not drawn in a capability's flow.

```csharp
[Collaborator(Name = "Payments", System = "Payments", Direction = Direction.Downstream, Responsibilities = ["Takes payment"])]
public class CheckoutClient { }

[Collaborator(Name = "Checkout", System = "Ordering", Direction = Direction.Upstream, Responsibilities = ["Takes payment"])]
public class PaymentsEndpoint { }
```

```ts
@Collaborator({ name: "Payments", system: "Payments", direction: Direction.Downstream, responsibilities: ["Takes payment"] })
export class CheckoutClient {}
```

- **Downstream:** the responsibilities of the called app or system that the call uses. The call is drawn only with a non-empty list, and the flow
  continues into the classes of that app that carry them. A text the called app does not carry draws the app or system but enters no class.
- **Upstream** (and `User`, which is always upstream): the responsibilities of this app that the call serves. The caller is drawn, and its class
  entered, only when the drawn capability is in its list, or is named by the caller's downstream link.
- **No list:** the collaborator is not drawn in any capability's flow (it still shows in the CRC, diagrams and explorer).
- **`Important`:** the class is noteworthy for these capabilities. Shown on the capability page, in the explorer and by `show`/`relations`; no edge and no flow step.
- **Unknown name:** a link naming a responsibility no app has is a warning, `<class> links to the responsibility '<x>', which no app has`.
- **Not in** the CRC, LikeC4, Backstage or Datadog output. It is in `describe` (format 0.16) and the graph json.

### `Direction`

| Value | Meaning |
| --- | --- |
| `Upstream` | The collaborator sends data to (calls) the application. |
| `Downstream` | The application sends data to the collaborator. |

### `Interaction`

| Value | Meaning |
| --- | --- |
| unspecified | An ordinary call or dependency. `Direction` says who calls whom. |
| `Publishes` | This class publishes events to the collaborator. Implies `Downstream`. |
| `Consumes` | This class consumes events from the collaborator. Implies `Upstream`. |

The collaborator is whatever the publisher and the consumer both name: a queue, a topic or a broker, another application or a system.
It does not need an `[App]` of its own and it does not need `Kind = AppKind.Queue`: a `Collaborator` on each side is enough. In
TypeScript it is `interaction: Interaction.Publishes` (`Interaction` is exported from `@haya/annotations`, like `Direction`).

```csharp
[Collaborator(Name = "Order Events", System = "Shop", Interaction = Interaction.Publishes, DataDescription = "OrderPlaced")]
public class OrderAnnouncer { }          // in the publishing app

[Collaborator(Name = "Order Events", System = "Shop", Interaction = Interaction.Consumes, DataDescription = "OrderPlaced")]
public class OrderHandler { }            // in the consuming app
```

- `haya app impact --through-events` (and `system impact`, and the `impact` MCP tool with `throughEvents`) follows a publisher to everyone
  who consumes from the same collaborator: when the publisher is down, the consumers are affected, and so is whatever depends on
  them, plain or through events. The broker is the way through and is not listed as affected.
- Both sides use the same `Name` and `System`. A consumer that is also a publisher continues the walk.
- `Publishes` and `Consumes` imply the direction. Writing a `Direction` that says the opposite (`Publishes` with `Upstream`,
  `Consumes` with `Downstream`) is an error with the file and line; writing the one it implies is allowed.
- A `User` may not have an `Interaction`: a user only calls the application, so the analyser rejects it with an error.
- A link to a queue with no `Interaction` still counts as a plain dependency. `impact --through-events` says how many such links it
  met, and what to add.
- The link is stored from the application that declares it to the collaborator, for a consumer as for a publisher, so
  `app uses` lists the broker for both and `app used-by <broker>` lists both. Backstage and Datadog still follow `Direction`.

### `Relationship`

| Value | Meaning |
| --- | --- |
| `Owned` | The team owns the collaborator. |
| `Shared` | The team shares the collaborator with other teams. |
| `Internal` | The collaborator is part of the same system. |
| `External` | The collaborator is part of a different system or organisation. |

`Relationship` says where the collaborator sits. What it is, an application, an agent or a mobile app, is its `Kind`.

## User

Whoever or whatever uses the application: a person, an AI agent or a mobile app. A user is a collaborator preset: it takes the
collaborator's properties, with the direction always `Upstream` and a `Kind` of `Person` unless you say otherwise. A user has no
application of its own, so it has no `App` and belongs to no system.

```csharp
[User("Customer", Relationship = Relationship.External, Description = "Pays for the items in their cart",
    DataDescription = "Uses the payments API")]
[User("Shopper App", Kind = AppKind.MobileApp, Relationship = Relationship.External,
    Description = "iOS and Android app of the shop", DataDescription = "Checks out a cart")]
[User("Support Agent", Kind = AppKind.Agent, Description = "LLM agent that helps the support team",
    Protocol = "MCP", DataDescription = "Refunds an order")]
public class PaymentsController { }
```

```ts
@User("Customer", { relationship: Relationship.External, description: "Pays for the items in their cart",
  dataDescription: "Uses the payments API" })
@User("Support Agent", { kind: AppKind.Agent, description: "LLM agent that helps the support team",
  protocol: "MCP", dataDescription: "Refunds an order" })
export class PaymentsController {}
```

| Property | Required (TS) | Default | Description |
| --- | --- | --- | --- |
| `Name` | yes | | Name of the user. C#: the constructor argument, `[User("Customer")]`, or `Name = "Customer"`. TypeScript: the first argument. |
| `Kind` | | `Person` | `Person`, `Agent` or `MobileApp`. |
| `Description` | | | Who or what the user is. This is the user's own description, shown on its node. |
| `DataDescription` | | | The arrow: what the user sends or does. Labels the relationship in the diagrams, like any collaborator's. |
| `Relationship` | | `Internal` | `External` for a user outside the organisation (a customer), `Internal` for one inside it (support staff). |
| `Protocol` | | | How the user talks to the application, e.g. `HTTPS`, `MCP`. |
| `Technology` | | | What the user is built with, e.g. `Swift / Kotlin`. |
| `Repository`, `Owner` | | | As on a collaborator. |
| `Responsibilities` | | none | Responsibilities of this application the user's interaction serves. See [Responsibilities on a link](#responsibilities-on-a-link). |
| `App` | | the application of its project | The application the user uses: see [which application a class belongs to](#which-application-a-class-belongs-to). |

- **Where it goes.** On any class. On a screen or a controller it says where the interaction happens, and the class is the
  component the user attaches to. On the class that carries `[App]` it attaches to the application as a whole (the class is
  still a component of its application, but the user names no class), and in a project with several applications it belongs
  to the application that class declares.
- **One user per name.** A user is matched by name, ignoring case, so declarations on several classes, or in several
  applications, are one user with one node and one relationship per declaring class. Its description is the first one in
  source order (file, then declaration order). Two declarations that give different descriptions are a warning.
- **`System`, `Direction` and `Interaction`** have no meaning for a `User`: the analyser rejects them with an error, and a `User` without a
  name is an error too. A plain `[Collaborator(Kind = AppKind.Person)]` is also a user, and is not held to this: it says what a
  collaborator may, so a person the application notifies is `Direction = Downstream` on a collaborator of kind `Person`.
  `User` is the shorter form for the usual case, an upstream user.
- **Drawing.** A person is drawn as `Person` (`Person_Ext` when external). Mermaid C4 has no shape for an agent or a mobile app,
  so those are drawn as `System` (`System_Ext` when external) with `[AI agent]` or `[Mobile app]` first in the description.
  The explorer draws the three kinds with their own glyph and lists them under Users.
- Users are left out of the Backstage and Datadog output, which have no matching entity.

## Custom attributes with defaults (C#)

Derive from `ResponsibilityAttribute`, `ImportantAttribute`, `CollaboratorAttribute`, `UserAttribute` or `AppAttribute` to create your own attribute, and put
the matching defaults attribute on it to bake in values:

| Base attribute | Defaults attribute | Properties |
| --- | --- | --- |
| `Responsibility` | `ResponsibilityDefaults` | Same as `Responsibility`. |
| `Important` | `ImportantDefaults` | Same as `Important`. |
| `Collaborator` | `CollaboratorDefaults` | Same as `Collaborator`. |
| `User` | `UserDefaults` | `Name`, `Kind`, `Description`, `DataDescription`, `Relationship`, `Protocol`, `Technology`, `Repository`, `Owner`, `Responsibilities`, `App`. |
| `App` | `AppDefaults` | Same as `App`. |

```csharp
[CollaboratorDefaults(Name = "Payments", System = "Acme", Protocol = "gRPC")]
public class CallsPaymentsAttribute : CollaboratorAttribute { }

[CallsPayments(DataDescription = "Charge a card")]
public class CheckoutHandler { }
```

- `Responsibilities` can be a default too; one written at the usage site replaces the default list rather than adding to it.
- Only properties you set on the defaults attribute are defaults; a property you leave out behaves as it does on the
  base attribute.
- A value at the usage site overrides the default. For a chain of custom attributes, a derived attribute's defaults
  override those of its base attribute.
- Custom attributes can be defined in the analysed source or in a compiled assembly (for example a NuGet package).
- TypeScript has [an equivalent](#custom-annotations-with-defaults-typescript).
- A custom attribute without a defaults attribute is still recognised; it simply has no defaults.
- The defaults attribute is not itself reported as a responsibility, important class, collaborator, user or app.

## Custom annotations with defaults (TypeScript)

TypeScript has no attribute inheritance, so a custom annotation is declared with one of five functions from
`@haya/annotations`:

| Annotation | Declare with | Used as |
| --- | --- | --- |
| `@Responsibility` | `defineResponsibility({...})` | class decorator |
| `@Important` | `defineImportant({...})` | class decorator |
| `@Collaborator` | `defineCollaborator({...})` | class decorator |
| `@User` | `defineUser({...})` | class decorator; a `name` in the defaults makes the name argument optional |
| `app()` | `defineApp({...})` | top-level call, once per package |

```ts
export const CallsPayments = defineCollaborator({ name: "Payments", system: "Acme", protocol: "gRPC" });

@CallsPayments({ dataDescription: "Charge a card" })
export class CheckoutHandler {}
```

- The options are the same as those of the annotation being wrapped. Options already given as defaults are no longer
  required, and the argument can be left out (`@CallsPayments()`) when nothing required is left.
- An option at the usage site overrides the default.
- The `define...` call must be the initialiser of a `const` and its options must be static, with the same rules as the
  annotations. Anything else is reported with file and line, once, at the `define...` call.
- It may be declared in another file or in a linked workspace package, and imported (also under another name).
- A custom `app` counts as the project's single `app`.
- A function you wrote yourself that calls `Collaborator(...)` is not recognised; use `defineCollaborator`.
- Declarations that only exist as compiled `.d.ts` files (a package installed from a registry) do not work: TypeScript
  does not keep the options in declaration files.

The C# equivalent is [custom attributes with defaults](#custom-attributes-with-defaults-c).
