# Graph format

The graph that `haya diagram -f html` embeds in the page and the viewer reads. It is resolved from the apps by `Graph.ofApps`
in `Haya.Core`, written by `Encode.graph`, and identical on both stacks. The current version is `0.11`. It is an internal
format for the page: it may change between versions, so read the [describe format](describe-format.md) if you need data
to consume.

## Where it is

One `<script type="application/json" id="haya-data">` element in the page. `<` and the line separators U+2028 and U+2029 inside
values are written as `\u` escapes, so the document is still valid JSON and no value can end the script element.

## Document

```json
{
  "edges": [
    { "from": "web_shop", "to": "ordering_payments_api", "direction": "Upstream", "protocol": "HTTPS", "label": "Request payment",
      "toComponents": [ "ordering_payments_api__payments_controller" ] }
  ],
  "nodes": [
    { "id": "ordering", "kind": "system", "name": "Ordering", "ownSystem": true, "relationship": "Owned" },
    {
      "id": "ordering_payments_api", "kind": "app", "name": "PaymentsApi", "parent": "ordering", "hasMeta": true,
      "appKind": "Api", "relationship": "Owned", "description": "Handles processing payment for a shopping cart",
      "tech": ".NET 10 / ASP.NET Core", "owner": "Ordering Team", "repository": "org/payment-api",
      "tier": "1", "lifecycle": "production", "responsibilities": [ "Handles order processing" ],
      "components": [ { "id": "ordering_payments_api__payments_controller", "name": "PaymentsController", "source": "HayaEcomm.cs" },
        { "id": "ordering_payments_api__pricing_rules", "name": "PricingRules", "source": "Pricing.cs", "important": [ "Applies the discount and tax rules" ] } ]
    }
  ],
  "version": "0.11"
}
```

The optional `viewer` object (`detail`, and `complexity` with `systems` and `links`: four numbers each) is written only when the
[configuration](configuration.md) sets viewer settings; it does not change the version. The viewer ignores what is missing.

Nodes are sorted by `id`; edges keep the order in which the apps and collaborators appear. Empty strings and empty lists are left out.

## Nodes

| Field | Notes |
| --- | --- |
| `id` | Lower-case name with `_` between words: `system_app` for an app, the system name for a system. The same ids as the Mermaid output. |
| `kind` | `system`, `app` or `user`. |
| `name` | The name as written. |
| `parent` | Apps only (a user has no system): the `id` of the system it is in. Left out when the app has no system. |
| `ownSystem` | Systems only. `true` when the system holds apps of ours (the viewer draws a boundary), `false` for another system known only from collaborators. |
| `hasMeta` | Apps only (a user has no `App` to be without). `true` when the app has its own `[App]`; `false` when it is known only from a collaborator that names it. |
| `appKind` | `Service`, `WebApp`, `Api`, `Worker`, `Database`, `Queue`, `Person`, `Agent` or `MobileApp`. Left out when unspecified. On a `user` node it is the kind of user: `Person`, `Agent` or `MobileApp`. |
| `relationship` | `Owned`, `Shared`, `Internal` or `External`. For a node known only from a collaborator, what that collaborator said. |
| `description`, `tech`, `owner`, `repository`, `tier`, `lifecycle` | From the app's `App`; for a node known only from a collaborator, from that collaborator. |
| `responsibilities` | Apps with an `App` only: the description of each responsibility. |
| `metrics` | Apps and systems, optional (0.11, [ADR038](../adr/ADR038-code-metrics.md)): the size and complexity of the code, as raw sums: `{ "annotatedLloc", "annotatedTypes", "cc", "cogc", "lloc", "loc", "maxCc", "maxCogC", "methods", "types" }`, the same object as an app's `metrics` in the [describe format](describe-format.md). Left out when the code was not measured. For an app it is the roll-up over its analysed types. A system's is its types counted once, the same totals as `system show` and the query index: a type that several apps share (a project that holds several apps) is counted once in the system, though in each of the apps. It needs the type graphs, which `diagram -f html` has when it analyses code; from a describe file the system's metrics are those of its apps added up, so a shared type is counted per app. Ratios (density, typical method) are not stored: the viewer divides the sums. |
| `components` | Only with `diagram --detail components`, and on apps with an `App` only: each class that carries a responsibility, `Important` or collaborator, once, as `{ "id", "name", "source", "responsibilities", "important" }`, sorted by name then source. `id` is the app id, `__` and the class name (`_2`, `_3` for a second class of the same name in the app), the same alias as in the component diagram. `source` is relative to the analysed root, or `Assembly::Namespace.Type` for a referenced assembly. `source`, `responsibilities` and `important` (the descriptions of its `Important`, as strings) are left out when empty. `noteworthyFor` (the responsibility texts its `Important` names, [ADR045](../adr/ADR045-collaborator-responsibilities.md)) is optional and left out when empty. `important` was added in `0.8` ([ADR028](../adr/ADR028-important-attribute.md)). `tags` (the class's tags, as strings, left out when empty) was added in `0.9` ([ADR029](../adr/ADR029-tags.md)). `metrics` (the class's own `{ "cc", "cogc", "lloc", "loc", "maxCc", "maxCogC", "methods" }`, only with `--detail members`, left out when not measured) was added in `0.11`. Added in `0.3` ([ADR014](../adr/ADR014-components-in-the-explorer-panel.md)). |

With `diagram --detail members` a component may also have, each left out when empty (added in `0.4`, [ADR017](../adr/ADR017-member-detail.md); `dependsOn` and `usedBy` replaced `uses` in `0.5`, [ADR018](../adr/ADR018-component-dependencies.md); `dependsOn` was renamed `uses` in `0.6`, [ADR022](../adr/ADR022-graph-uses-key.md); the node kind `person` was renamed `user` in `0.7`, [ADR027](../adr/ADR027-app-and-user-attributes.md)):

| Field | Notes |
| --- | --- |
| `constructors` | Each public constructor's parameters in order, as `[ { "name", "type" } ]`. |
| `uses` | The other components of the same app this class reaches in code, directly or through unannotated types, as `{ "id", "via" }`: `via` is the names of the unannotated types in between along the shortest chain, `[]` when direct. In the order of the class's dependencies (name, then source). |
| `usedBy` | The `id`s of the components of the same app whose `uses` names this one, in component order. |
| `members` | The public members declared on the class: `{ "kind", "name", "type", "parameters" }`, `kind` being `Method`, `Property`, `Field` or `Event`. `parameters` only for methods (and C# indexers). Types are as the language writes them. |

Language is not part of the graph.

## Edges

| Field | Notes |
| --- | --- |
| `from`, `to` | Node ids. With a collaborator `Direction` of `Upstream` the other node is the source, except for a `Consumes` interaction, whose edge still runs from the consumer. |
| `direction` | `Upstream` or `Downstream`, as written on the collaborator. |
| `interaction` | `Publishes` or `Consumes` when the collaboration carries events, left out otherwise (0.10). Such an edge always runs from the application that declares it to what it publishes to or consumes from, whatever its `direction`. |
| `responsibilities` | The collaborator's `Responsibilities` (strings), left out when empty ([ADR045](../adr/ADR045-collaborator-responsibilities.md)). |
| `protocol` | The collaborator's `Protocol`. |
| `label` | The collaborator's `DataDescription`. |
| `fromComponents`, `toComponents` | The class ids at each end, left out when empty. The end with the collaborator: the class it is on. The other end, when it is one of our apps: its classes whose collaborators name this app back. Empty means the node as a whole. The viewer draws lines to these when an app is opened. Only with `diagram --detail components`. Added in `0.3`. |

An edge goes to the app when the collaborator names an app in one of our systems, and to the system when it is in another system.
A collaborator that points at its own app is left out. The viewer draws one line per pair of nodes however many edges there are.

## How nodes are resolved

The rules are those of the level 2 diagram ([ADR007](../adr/ADR007-container-diagram-and-app-kind.md),
[ADR011](../adr/ADR011-interactive-html-explorer.md)):

- An app with an `App` (and a `Name`) is a node; one without has no identity and is skipped.
- A system that holds such an app is an own system. A collaborator without a system takes its owner's system, or `External`
  when it is external.
- A collaborator naming an app in an own system, with no `App` of its own, becomes an app node with `hasMeta` `false`.
- A user (a collaborator declared with `User`) with a `Name` becomes a `user` node: its `id` is `user_` and the name, it has
  no `parent`, and users with the same name (ignoring case) are one node. Its description is the first one in source order
  that is not empty, and its `appKind` and `relationship` are those of that declaration. One without a name is skipped.
- A collaborator in another system becomes a system node. When apps disagree about the same node, the one with its own
  `App` wins, then the first in order.
