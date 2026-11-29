# ADR022: The graph's `dependsOn` is renamed `uses`

Date: 2026-11-29  
Status: Accepted  
Author: dburriss  
Supersedes: the key name in [ADR018](ADR018-component-dependencies.md)

### Context
ADR018 gave each graph component `dependsOn` and `usedBy`. The query CLI (see the design in `research/haya-query-cli-design.md`)
asks "what does this use?" and "what is it used by?", with the verbs `uses` and `used-by`. Keeping `dependsOn` in the graph would
leave two vocabularies for one relationship.

### Decision
- A graph component's `dependsOn: [{ id, via }]` is renamed `uses`. `usedBy` is unchanged. Semantics are unchanged (ADR018).
- Graph format `0.5` becomes `0.6`. Describe format `0.6` becomes `0.7` although its keys do not change (it holds `dependencies`),
  so that the two formats that ship together move together. Describe `0.0` to `0.6` still decode.
- `Graph.Component.DependsOn` becomes `Uses`; the explorer reads `uses` and its panel section reads **Uses**.
- Not renamed: `dependsOn` in the Backstage and Datadog outputs. Those are the catalogs' own schema keys.
- No alias and no reading of the old key: the graph is internal to the html page that embeds it, and the project is in beta.

### Consequences
- Breaking for anything that read graph `0.5` JSON by key. Graph pages produced by an older `haya` keep working because the
  page embeds its own viewer.
- `src/Haya.Core/ViewerAssets.fs` is regenerated (`bun run gen` in `src/Haya.Viewer`).
