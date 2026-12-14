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
- Per team (what a team must hold in its head) is the leaning, over per system. It needs the owner roll-up. See prior art below.

## Prior art: how others measure team cognitive load

No validated formula was found that turns architecture and ownership into a per-team load number. What exists:

1. **Surveys (most common).** Team Topologies splits load into intrinsic (domain and tech), extraneous (platform, tooling,
   process friction) and germane (learning, design). Thoughtworks
   [uses an assessment template](https://www.thoughtworks.com/radar/techniques/team-cognitive-load) based on it, asking how hard
   teams find it to build, test and run their services, and compares as-is with to-be structures. Subjective, covers
   everything (roadmap, comms), no scoring method or thresholds published.
2. **Ownership counts (rule of thumb).** Services, domains or on-call load per team. Cheap, but no sourced thresholds.
3. **Coordination cost from dependencies (research).** Socio-technical congruence (Cataldo et al.) builds a coordination
   requirements matrix from task assignment and dependencies and compares it with the communication that actually happens
   ([review](https://fsktm.um.edu.my/fsktm/images/RESEARCH/PUBLICATION/2022/Scopus/1-RA_Assessing%20the%20impact%20of%20socio-technical%20congruence%20in%20software%20development_%20%20a%20systematic%20literature%20review.pdf),
   [longitudinal study](https://arxiv.org/pdf/2105.08198)). Findings are mixed: faster fixes when coordination matched need,
   logical dependencies (files that change together) mattered more than call or data dependencies, and the effect on quality
   was weaker than hoped. A [recent paper](https://arxiv.org/html/2606.16725) proposes Average Organizational Coupling
   (developer overlap across services) as a proxy for inter-team interdependence, computed from version control.
4. **Code coupling (propagation cost).** How tightly files couple, directly and indirectly. Describes the system, not a team.

Not found: anything on CodeScene or Backstage specifics. Check their docs before claiming a gap there.

### What it means for Haya

- Haya's inputs (apps per team, outbound collaborators, distinct teams reached, complexity) are the structural half of
  "coordination requirements". Real but only partly predictive.
- Cross-team edges are the strongest signal and should weigh more than in-team edges. Inbound dependents (blast radius) are a
  separate axis, not part of the load a team carries.
- Name it **structural load** (technical surface), not cognitive load. The human side (roadmap, comms, interrupts) is out of scope.
- Make **per team** the primary unit, using the owner roll-up. This resolves the open question above.
- Validate against a survey: run the Team Topologies assessment on a few teams and check the ranking matches. Most published
  approaches skip this step.
- Candidate per-team components, shown separately in a transparent weighted sum: apps owned, ADR038 complexity aggregate,
  distinct `Tech`, distinct external teams reached via collaborators, events consumed and published.

## Limits to keep in view

- Blast radius only exists for annotated apps; unannotated code has no edges.
- Complexity is measured over all analysed types for an app, but only annotated types carry per-type numbers.
- Metrics are a signal of where to look. They do not say the code is bad.

## Suggested order

1. Owner roll-up: per team, the apps owned, collaborators reached and distinct external teams. Per team is the primary unit
   for load, so everything after builds on it.
2. Metrics per annotated type and per app (ADR038). Done, so there is data to roll up.
3. `haya hotspots` with the inputs shown.
4. Viewer colouring on the existing heat ramp, with a metric toggle (a border carries one signal at a time).
5. A structural load composite per team, only after seeing 1 to 4 on real data, and checked against a Team Topologies survey.
