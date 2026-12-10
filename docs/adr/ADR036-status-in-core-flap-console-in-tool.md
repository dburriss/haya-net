# ADR036: `Flap.Console` only in `Haya.Tool`; a shared pure `Status` in `Haya.Core`

Date: 2026-12-10  
Status: Accepted  
Author: dburriss  
Builds on: [ADR004](ADR004-fable-compatible-core-libraries.md) and [ADR021](ADR021-flap-cli-parser.md)

### Context
The spinner ([ADR035](ADR035-spinner-on-stderr.md)) must print the same text on both CLIs. Flap 0.1.0 (bumped from 0.0.2) and Flap.Console 0.1.0 provide a
`Driver` and `Spinner`. Fable compiles the package, but `tsc` rejects the TypeScript it generates for `Markup`, `Region` and `Bullets` (an upstream codegen problem),
and `Driver` is .NET only.

### Decision
- `Haya.Core` stays free of `Flap.Console`. `Haya.Core.Status` (pure, Fable-safe) holds the labels, lines and terminal byte strings, mirroring Flap's `Driver` bytes.
- `Haya.Tool` uses Flap's `Driver` through `Busy.fs`; `Haya.Bun` has `status.ts` on top of `Status`.
- The two are pinned by parity tests: a golden byte string shared between .NET `StatusTests`/`BusyTests` and `status.test.ts`.

### Consequences
- Off a terminal the output is today's lines, not `Driver`'s `message...` / `done:` wording.
- `Status.seconds` replaces `ToString("0.#")` and may differ from it at rounding edges.
- Wide characters (CJK, emoji) are only approximated in the Bun frame width (UTF-16 unit count); the .NET side measures display width.
- When Flap.Console compiles cleanly under Fable and `tsc`, `Status` can be replaced by it.
