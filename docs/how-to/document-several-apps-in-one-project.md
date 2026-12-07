# How to document several apps in one project

Use this when one project (a C# assembly, or a TypeScript package with one `package.json`) holds more than one application:
a monorepo with an API, a worker and an admin site that share a folder and a build, say. A project that declares one
application needs none of this.

The [monorepo example](../../examples/monorepo) is a complete, working version of the steps below, in C# and TypeScript.

## 1. Declare each app on a class

Put `App` on one class per application, usually its entry point. Give them the same system if they belong together.

```csharp
[App(Name = "StorefrontApi", System = "Shop", Owner = "Storefront Team", Kind = AppKind.Api)]
public class StorefrontApi;

[App(Name = "OrderWorker", System = "Shop", Owner = "Fulfilment Team", Kind = AppKind.Worker)]
public class OrderWorker;
```

```ts
@App({ name: "StorefrontApi", system: "Shop", owner: "Storefront Team", kind: AppKind.Api })
export class StorefrontApi {}

@App({ name: "OrderWorker", system: "Shop", owner: "Fulfilment Team", kind: AppKind.Worker })
export class OrderWorker {}
```

A class that carries only `App` is a class of its app (it is in the app's `components` in `describe --detail members`), and the
place Haya starts from when it works out which app the other classes belong to (step 2). It has no responsibility, so it is not
a CRC section and not a box in the diagrams.

## 2. Say which app every other class belongs to

With one app in the project, a class belongs to it. With several, Haya cannot tell from the project, so a `Responsibility`,
`Important`, `Collaborator` or `User` names its app with `App` (TypeScript: `app`):

```csharp
[Responsibility(App = "OrderWorker", Description = "Books a shipment for every placed order")]
[Collaborator(Name = "Parcel Carrier", App = "OrderWorker", Relationship = Relationship.External,
    Direction = Direction.Downstream, System = "Carrier", DataDescription = "Book shipment")]
public class ShipmentBooker { }
```

```ts
@Responsibility({ app: "OrderWorker", description: "Books a shipment for every placed order" })
@Collaborator({ name: "Parcel Carrier", app: "OrderWorker", relationship: Relationship.External,
  direction: Direction.Downstream, system: "Carrier", dataDescription: "Book shipment" })
export class ShipmentBooker {}
```

A class used by two apps carries one attribute per app. It is then a component of both, with a responsibility each:

```csharp
[Responsibility(App = "StorefrontApi", Description = "Records what customers do")]
[Responsibility(App = "AdminPortal", Description = "Records what the support team does")]
public class AuditLog { }
```

A `User` goes on any class, with the same `App`. On the class that carries `[App]` it attaches to the app as a whole; on any
other class it attaches to that class, which shows where the interaction happens.

A class can leave `App` out when an app uses it. Haya places a class that names none with every app whose classes reach it,
directly or through other classes (including classes that carry no attribute). In the example `PricingRules` has no `App`: `CheckoutService`
(`StorefrontApi`) uses `PriceList`, which uses `PricingRules`, so `PricingRules` is a class of `StorefrontApi`. A class that two apps
reach belongs to both. Name the app when no app reaches a class, or when you want it somewhere else.

An app can name another app of the same project as a collaborator, as `StorefrontApi` does for `OrderWorker` in the example.
Use `System = "Shop"` (the shared system) and leave out `Description`: the diagram takes it from the app.

## 3. Generate the output

Run Haya as for any project. The input is the solution (C#) or the project folder (TypeScript):

```bash
cd examples/monorepo/dotnet/Shop
haya crc -cc -o CRC.md ../Monorepo.sln
haya diagram --detail apps -o apps.mermaid ../Monorepo.sln
```

```bash
cd examples/monorepo/typescript
bun run ../../../src/Haya.Bun/haya.ts crc -cc -o CRC.md .
```

The CRC document has one section per app, and the C4 diagrams show the three apps inside the system. `haya describe` writes
all of them into one file, one entry per app.

## What goes wrong

Haya reports these on stderr:

| Message | Cause | Fix |
| --- | --- | --- |
| `Lost is left out: ... declares several apps ('A', 'B')` (warning) | A class in a project with several apps names none, and no app's classes reach it | Add `App = "A"`, or use it from a class of the app |
| `... names the app 'X', which is not declared` (warning) | `App` has a name no `[App]` declares, or a typo | Fix the name. The class stays with its project's app |
| `The app 'X' is declared twice in P` or `... in P and in Q` (error) | Two `[App]` with the same name, compared without case | Rename one |

A class that is left out does not appear in any output, so treat the warning as a mistake to fix. The rules in full, and how a
project with no app of its own is placed, are in
[which application a class belongs to](../reference/attributes.md#which-application-a-class-belongs-to). The reasoning is in
[ADR027](../adr/ADR027-app-and-user-attributes.md).
