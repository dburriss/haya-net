# Choosing the class for each attribute (C#)

An attribute is only as useful as the class it sits on: the CRC card, the explorer and `find` all report "this class
does X, talks to Y". Put each one where that sentence is true. Use the class name and what the class does as the
signal.

| Attribute | Put it on | Not on |
| --- | --- | --- |
| `App` | The entry point: `Program` or `Startup` (or `[assembly: App]` when the project holds one app). | A controller, a use case, a domain class. |
| `User` | Where outside callers enter: controllers, minimal-API endpoint classes, message or MCP tool entry points. | `Startup`, `Program`, anything callers never reach directly. |
| `Collaborator` | The class that talks to the other side: names containing `Controller`, `Client`, `Service`, `Handler`, plus `Gateway`, `Store`, `Repository`, `Publisher`, `Consumer`. | `Startup` or `Program`. They register the clients and read the base URLs, but they do not interact with the collaborator. |
| `Responsibility` | The class that does the work (see below). | Wiring, DTOs, entities, one per method. |
| `Important` | The one class holding a rule or decision someone must find (pricing, retry policy, a legacy parser). | Anything merely central or large, and any class that already carries a `Collaborator` or `Responsibility` (it is findable already). |

## Startup and Program are wiring

`Startup` (and `Program`) is where you find base addresses, queue names and connection strings, so it is tempting to
hang every `Collaborator` there. Read it for facts, then put the attribute on the client, handler or store that
uses them. Only `App` belongs on these classes. If the wiring file is the only place a collaborator shows up (an SDK
registered but wrapped by nothing), put it on the class that calls the SDK; if there is none, leave it out and say so.

## Collaborators follow the call

- Outbound HTTP/gRPC: the typed client (`PaymentsClient`), `Direction.Downstream`.
- Database, cache, blob store: the store or repository (`SqlOrderStore`), or the class that wraps the SDK.
- Publishing events: the publisher (or the service that calls the broker), `Interaction.Publishes`.
- Consuming events: the handler or consumer that receives the message, `Interaction.Consumes`.

## Shared adapter projects

When the client lives in a library several apps reference (a shared `Payments.Client` project), put the `Collaborator` on
the client implementation, once for each app that actually calls it, each with its own `App =`. Do not put one on the
library for "everyone", and do not add one for an app that only references the project but never calls it.

## Controllers with the same caller share one DataDescription

Each distinct `DataDescription` on a `User` or an `Upstream` `Collaborator` draws its own arrow in the diagram. When
several controllers are called by the same caller, give them the same `DataDescription` (describe what the caller does
with the app, not which controller it hits), or the diagram shows one arrow per controller. Write a different one only
when the caller really sends different data.

## Where Responsibility goes: thin edges, orchestrating core

A controller or message handler is usually a thin layer: it translates a request into a call. Find who does the work.

1. The class that orchestrates the use case (an application service or use case: `PlaceOrderUseCase`,
   `OrderService`, a command handler in the core or domain project) carries the `Responsibility`.
2. A controller or handler carries it only when it holds the logic itself (no orchestrator behind it, or it validates,
   branches and calls several collaborators).
3. A thin controller still gets its `User`, and a thin handler its `Collaborator`, because those describe the edge.
4. A use case in a shared library used by several apps gets one `Responsibility` per app, each with `App =`.

Check: read the controller or handler body. A line or two delegating to another class means the
`Responsibility` belongs on that other class.

## When several classes could carry it

- A pass-through facade (`ShipmentService` that only forwards to a use case) is not where the work is: follow the call to
  the use case. A DI helper (`InfrastructureModule`, `ServiceCollectionExtensions`) is wiring, like `Startup`.
- Two controllers in one app can differ: the one that delegates to a use case is thin, the one that validates,
  calls a client and shapes the result inline carries its own `Responsibility`.
- Several layers (Api, Application, Domain, Infrastructure) are one app unless they deploy separately: library classes
  you annotate name the app with `App =`.
- When a class could carry a collaborator or a responsibility, prefer the one closest to the call or the logic, then the
  nearest `Controller`, `Client`, `Service` or `Handler`; never the wiring.
