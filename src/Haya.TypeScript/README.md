# @haya/annotations

Annotations for documenting a **TypeScript** codebase with Haya: the TypeScript counterpart of the C# `Haya`
package (`src/Haya`). The annotations do nothing at runtime. `haya` (see `src/Haya.Bun`) reads them statically
with the TypeScript compiler API and never executes your code.

```ts
import { AppKind, Collaborator, Direction, app, Relationship, Responsibility } from "@haya/annotations";

app({ name: "PaymentsApi", system: "Ordering", owner: "Ordering Team", technology: "Bun / TypeScript", kind: AppKind.Api });

@Responsibility({ description: "Handles order processing" })
@Collaborator({ name: "Checkout", direction: Direction.Upstream, relationship: Relationship.Internal })
export class CreditCardPaymentUsecase {}
```

- `@Responsibility({...})` and `@Collaborator({...})` are class decorators and are repeatable.
- `@Important({ description, app? })` marks a class worth surfacing, with the reason, without a CRC card. It is not repeatable; the class appears in the explorer and diagrams, and in the CRC under "Noteworthy components".
- `@App({...})` goes on the application's entry point class, once per application: a package can declare several, and a class
  belongs to the application of its own package (the nearest folder with a `package.json`) or to the one it names with `app`.
  The class is not a component by itself.
- `app({...})` is a top-level call, once per package (the equivalent of the C# assembly-level `App`).
- `@System({ name, description?, owner?, repository? })` (on any class) and the top-level `system({...})` say what a system is, once per
  system, so the text is not repeated on every app (ADR041). The first non-empty value of each option wins; the `systems` section of the
  configuration fills what is left.
- A user of the application (a person, an AI agent or a mobile app) is a `@User("Customer", { kind: AppKind.Agent, ... })`: it is always upstream and has no system.
- Values must be static: string literals, template literals without substitutions, and `AppKind.*`, `Direction.*` /
  `Relationship.*` members. Otherwise `haya` reports an error with file and line.

To bake options into your own annotation, declare it with `defineResponsibility`, `defineImportant`, `defineCollaborator` or
`defineApp`; options written at the usage site override the defaults:

```ts
export const CallsPayments = defineCollaborator({ name: "Payments", protocol: "gRPC" });

@CallsPayments({ dataDescription: "Charge a card" })
export class CheckoutHandler {}
```

All options are in the [attribute reference](../../docs/reference/attributes.md); a walkthrough is in the
[TypeScript tutorial](../../docs/tutorials/getting-started-typescript.md). No special `tsconfig` settings are needed.

Status: the package is private and consumed from source (`"@haya/annotations": "file:..."`). It is not published yet.
