# Code metrics and cognitive load: exploration notes

Status: exploration. The metrics themselves are decided in [ADR038](../docs/adr/ADR038-code-metrics.md); the cognitive-load
composite and the hotspot view are parked here.

## Why

Haya knows what is annotated and who depends on it (blast radius, `Index.impactWith`), but not how big or tangled the code
behind it is. Crossing the two points at the systems that are both complex and high risk. The same numbers can colour the
html explorer (it already has a four-stop yellow to red heat ramp for systems and links, `src/Haya.Viewer/app.js`) and feed a
rough estimate of the cognitive load a team carries.

## Hotspot: complexity x blast radius

- Complexity side: the app aggregate from ADR038 (density, typical method, worst method), not the raw sum, which rewards size.
- Risk side: the number of apps, teams and users `impact` reaches for each app, which exists today.
- A score such as `complexity x (1 + affected apps)` is cheap, but ship it as `haya hotspots` that lists both inputs beside the
  score, with `--json`, so the ranking can be checked against what the team already knows hurts before any viewer work.
- Test of the idea: if the top ten on a real system match the team's pain, build the viewer layer. If not, stop there.

## Cognitive load

- Cyclomatic complexity is a weak proxy: it counts paths, not the cost of understanding them. Nested conditions read much
  harder than flat ones and score the same. Cognitive complexity (SonarSource) is closer, which is why ADR038 captures both.
- System-level load is more than code complexity. Candidate inputs, all in the model or cheap to add:
  - number of apps and types
  - fan-out (the collaborators an app depends on)
  - number of distinct technologies (`Tech`)
  - events consumed and published
  - code complexity (cognitive, density)
  - team span: how many owners touch a system
- If one number is wanted, make it a transparent weighted sum with the components shown, never an opaque score. Otherwise the
  discussion becomes about the weights instead of the system.
- Open: whether load should be per team (what a team must hold in its head) rather than per system. It needs the owner roll-up.

## Limits to keep in view

- Blast radius only exists for annotated apps; unannotated code has no edges.
- Complexity is measured over all analysed types for an app, but only annotated types carry per-type numbers.
- Metrics are a signal of where to look. They do not say the code is bad.

## Suggested order

1. Metrics per annotated type and per app (ADR038). Done first, so there is data.
2. `haya hotspots` with the inputs shown.
3. Viewer colouring on the existing heat ramp, with a metric toggle (a border carries one signal at a time).
4. A load composite, only after seeing 1 to 3 on real data.
