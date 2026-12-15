# Describe file format

The output of `haya describe` and an accepted input to every command. JSON or YAML with the same shape.

## Version 0.16 (current)

```json
{
  "apps": [
    {
      "app": {
        "name": "Orders", "description": "Accepts and tracks customer orders", "system": "Ordering",
        "repository": "https://github.com/org/orders", "owner": "Ordering Team",
        "tech": ".NET 10 / ASP.NET Core", "kind": "Api", "lifecycle": "production", "tier": "1"
      },
      "responsibilities": [
        { "description": "Creates and tracks orders", "componentName": "OrderService", "componentSource": "Orders/Orders.cs" }
      ],
      "importants": [
        { "description": "Applies the discount and tax rules", "componentName": "PricingRules", "componentSource": "Orders/Pricing.cs" }
      ],
      "collaborators": [
        {
          "name": "Payments", "system": "Billing", "description": "Takes payments for orders",
          "direction": "Downstream", "relationship": "Internal", "tech": "dotnet", "protocol": "HTTPS",
          "dataDescription": "Request payment", "repository": "https://github.com/org/payments", "owner": "Billing Team",
          "componentName": "PaymentsClient", "componentSource": "Orders/Orders.cs"
        },
        {
          "name": "Customer", "system": "", "description": "Places and tracks orders",
          "direction": "Upstream", "relationship": "External", "kind": "Person", "user": true, "tech": "", "protocol": "",
          "dataDescription": "Places an order", "repository": "", "owner": "",
          "componentName": "OrderEndpoints", "componentSource": "Orders/Orders.cs"
        }
      ],
      "components": [
        {
          "name": "OrderService", "source": "Orders/Orders.cs",
          "constructors": [ [ { "name": "payments", "type": "PaymentsClient" } ] ],
          "dependencies": [
            { "name": "PaymentsClient", "source": "Orders/Orders.cs", "via": [] },
            { "name": "StockClient", "source": "Orders/Stock.cs", "via": [ "ReservationService", "IStockApi" ] }
          ],
          "members": [
            { "kind": "Method", "name": "Place", "type": "Task<bool>", "parameters": [ { "name": "orderId", "type": "string" } ] },
            { "kind": "Property", "name": "Name", "type": "string" }
          ]
        }
      ],
      "language": "dotnet"
    }
  ],
  "detail": "members",
  "version": "0.16"
}
```

| Field | Notes |
| --- | --- |
| `apps[]` | One entry per application. |
| `app` | From `App`. `name` is the application's name. `tech`, `kind`, `lifecycle` and `tier` are left out when unset. May be absent. `repository` is a full URL (0.12): a slug is expanded against `repository.baseUrl` and an app with none gets `repository.default`, when the file is written. Collaborators never get the default. See the [configuration reference](configuration.md#repository-resolution). |
| `language` | What the analyser that wrote the file analysed: `dotnet` (`Haya.Tool`) or `javascript` (`Haya.Bun`). Left out when unknown, e.g. in a file written by hand. |
| `responsibilities[]` | `description`, plus the class (`componentName`) and file (`componentSource`, relative to where `haya` ran). |
| `tags` | 0.10: an optional array of strings on an `app` block and on each `responsibilities[]`, `importants[]` and `collaborators[]` entry: the tags of the attribute, normalised (lowercase, sorted). Left out when empty, read as none when missing. See [ADR029](../adr/ADR029-tags.md). |
| `importants[]` | From `Important`: `description`, plus the class (`componentName`) and file (`componentSource`). Left out when the application has none, and read as none when missing. See [ADR045](../adr/ADR045-collaborator-responsibilities.md), [ADR028](../adr/ADR028-important-attribute.md). |
| `collaborators[]` | From `Collaborator`, plus `componentName`/`componentSource`. `direction` is `Upstream`/`Downstream`; `interaction` is `Publishes` or `Consumes` and left out for an ordinary call (0.11, see [ADR030](../adr/ADR030-collaborator-interaction.md)); `relationship` is one of `Owned`, `Shared`, `Internal`, `External` (a missing one reads as `Internal`). `kind` is an app kind, left out when unset: `Person`, `Agent` or `MobileApp` for a user. `user` is `true` for a user (declared with `User`) and left out otherwise: a user is named by `name`, is `Upstream` and has no `system`. |
| `components[]` | Only with `describe --detail members`, left out when empty: each class with a responsibility, important description or collaborator, by `name` and `source` (as `componentName`/`componentSource`). `constructors` holds each public constructor's parameters in order. `members` holds the public members declared on the class: `kind` (`Method`, `Property`, `Field` or `Event`), `name`, `type`, and `parameters` for methods (and C# indexers). Types are as the language writes them (`Task<bool>` in C#, `Promise<boolean>` in TypeScript). See [ADR017](../adr/ADR017-member-detail.md) for what is left out. `dependencies`, left out when empty: the other annotated classes of the same app that this class reaches in code, by `name` then `source`, with `via` the unannotated types in between along the shortest chain (`[]` when direct). Best effort: see [ADR018](../adr/ADR018-component-dependencies.md) for what is followed and what is not. |
| `metrics` | 0.13, with `describe --metrics`: the size and complexity of the code ([ADR038](../adr/ADR038-code-metrics.md)). On an app, over every analysed type of the app: `types`, `annotatedTypes`, `annotatedLloc` and the sums below. On a `components[]` entry (also needs `--detail members`), for that class. Raw sums and maxima only, so an average is a division of two of them and an app's is never an average of averages: `loc` (physical lines of the declaration), `lloc` (lines that hold code, no blank or comment-only lines), `cc` (cyclomatic complexity, summed over the members), `cogc` (cognitive complexity, summed over the members), `methods` (members with a body), `maxCc` and `maxCogC` (the worst single member). Left out when not measured; read as not measured when missing. The same constructs are counted in C# and TypeScript; test code is not measured. |
| `shared` | 0.14, with `describe --metrics`, only when the analysed code has projects that belong to no single app and their types were measured ([ADR039](../adr/ADR039-describe-carries-system-metrics.md)): what a system total needs and a sum of the apps' `metrics` would get wrong. `own`: the app's totals without the shared types (the same keys as an app's `metrics`). `types[]`: the measured types of the shared projects that the app owns or reaches, each `name`, `source`, `annotated` (only when `true`) and a `metrics` object as on a class. `unplaced[]`: the same for the measured types of shared projects that no app owns or reaches, written on every app of the analysis. The app's `metrics` is `own` plus `types`. Tools count a shared type once per system, identified by `source` and `name`, and a type listed as unplaced in one file is placed when an app of another file reaches it. Left out otherwise; a file without it is read with the app's `metrics` as all its own code. |
| `detail` | What the document was asked to hold: `apps` (the default), `components` (the same as `apps` today) or `members` (adds `components[]`). Tells "not asked for" apart from "none". |
| `systems[]` | 0.15, top level, optional ([ADR041](../adr/ADR041-system-description.md)): what is said about a system as a whole, once per system and only when there is one. `name` is the system, as the apps name it with `system`; `description`, `owner` and `repository` (a full URL) are left out when empty. It comes from the `System` attribute and the `systems` section of the configuration, and tools take the systems of every file, merged by name: the first non-empty value wins, a different one is a warning. A system that is not in the file as an app's `system` or a collaborator's is ignored. Read as none when missing. |
| `responsibilities` (on `collaborators[]` and `importants[]`) | 0.16, optional list of strings ([ADR045](../adr/ADR045-collaborator-responsibilities.md)): the responsibilities, by text, that the link uses (downstream) or serves (upstream); on an important, the capabilities it is noteworthy for. Left out when empty; older files read as empty. |
| `version` | `"0.16"`. |

## Older versions (still read)

- `0.15`: the same without `responsibilities` on collaborators and importants (read as none).
- `0.14`: the same without `systems`.
- `0.13`: the same without `shared`. A system total read from such files is the sum of its apps' totals, so a type shared by several apps counts once per app, and there is no unplaced code.
- `0.12`: the same without `metrics`.
- `0.11`: the same shape. 0.12 changed no key, only the values: before it, `repository` was written as given, so it could be a slug (`org/orders`). Such a file is still read as it is; the site expands a slug against `github.com`, and `Merge` compares repositories as written.
- `0.10`: the same without `interaction` on collaborators (read as an ordinary call).

- `0.9`: the same without `tags` (read as none).
- `0.8`: the same without `importants[]` (read as none).
- `0.7`: the same, with `meta` for `app` and `appName` for `name` (on the app block and on collaborators). ADR027 renamed them; both spellings are read, and `haya describe` writes the new ones.
- `0.6`: identical; 0.7 only moved the version with the graph's `dependsOn` to `uses` rename (ADR022).
- `0.5`: same without `components[].dependencies` (read as none).
- `0.4`: same without `detail` and `components[]`.
- `0.3`: same without `collaborators[].kind`. The `relationship` values `InternalUser` and `ExternalUser` that earlier
  versions allowed are no longer read (an error): write `"kind": "Person"` with `Internal` or `External` instead. Before `user` (0.8), a collaborator of kind `Person` was a person: it is still read as a user.
- `0.2`: same without `lifecycle`, `tier` (in the app block) and `language`.
- `0.1`: same without `tech` and `kind` (in the app block).
- `0.0`: a single app at the top level (`meta`, `responsibilities`, `collaborators`) instead of `apps`.

See [ADR028](../adr/ADR028-important-attribute.md), [ADR027](../adr/ADR027-app-and-user-attributes.md), [ADR006](../adr/ADR006-multi-app-system-model.md), [ADR007](../adr/ADR007-container-diagram-and-app-kind.md), [ADR010](../adr/ADR010-datadog-command-and-language.md), [ADR013](../adr/ADR013-person-collaborators.md) and [ADR017](../adr/ADR017-member-detail.md).
