# Sample data

A C# organisation for the agent code-context evals. It is shaped like `examples/org-explorer` (the same nine systems and
apps, with the same metadata, responsibilities, collaborators and `via` chains), but it has real code behind it: domain
types, validation, mappers, repositories and services. A coding agent can answer questions about it by reading the code,
and Haya can describe and index it.

The data is not run. It only has to build, and its architecture has to match the describe files in
`examples/org-explorer/describe/`. Those files are generated from this code (`examples/org-explorer/generate-describe.sh`
describes each system's solution with `--metrics`), so this folder is also the source of the org-explorer example: a change
to the attributes (`Tags`, `Responsibilities`, `User`, `[assembly: System]`) or to the code shows up there after rerunning the script.
Keep both in step: run `check.ts --members`, `bun evals/code-check.ts --validate` and the `--validate` scripts of the evals afterwards.

## Layout

```
evals/sample-data/
  Directory.Build.props   net10.0, nullable, and references to src/Haya and Stubs (shared by every project)
  Stubs/                  fake vendor types (Npgsql, Kafka, Redis, gRPC, ...), marked auto-generated so Haya skips them
  CONVENTIONS.md          the brief the sample code was written to
  FACTS.md                index of the planted facts, with each system's count
  <System>/
    <System>.sln          every app of the system, for `dotnet build`
    FACTS.md              planted facts: the questions the code answers, with file and line
    <App>/
      <App>.sln           this app alone (what the evals' `haya index` reads)
      <App>.csproj
      <App>.cs            [assembly: App], the annotated classes
      *.cs                domain, validation, contracts and the unannotated services
```

There are nine systems (Analytics, Billing, Catalog, Identity, Notifications, Ordering, Shipping, Storefront, Warehouse)
and 50 apps in total. Each app has its own solution for the evals' index; each system's `.sln` builds the whole system and is what
`generate-describe.sh` describes (the tool reads one app per project that declares `[assembly: App]`).
`Ordering/Common` and `Billing/Contracts` are shared projects: they declare no app, are referenced by the apps that use them, and are only in the system's solution.
The tool then lists the shared types an app reaches and reports the code no app reaches (`LegacyPricingRules`, `DraftInvoiceTemplate`) as unplaced.

## Build

```bash
dotnet build evals/sample-data/Ordering/Ordering.sln     # one system
dotnet build evals/sample-data/Ordering/CheckoutApi/CheckoutApi.sln   # one app
```

The build has no NuGet restore beyond the Haya project reference, and it should produce no warnings.

## Check

`check.ts` describes every app with the Haya tool and compares the merged result with the org-explorer describe file
of its system:

```bash
bun evals/sample-data/check.ts                  # builds src/Haya.Tool first
bun evals/sample-data/check.ts --no-build       # uses the existing build
bun evals/sample-data/check.ts --members        # also compares each class's dependencies and via
bun evals/sample-data/check.ts --system Ordering
bun evals/sample-data/check.ts --tool <path>/Haya.Tool.dll
```

It compares the apps, the app fields (except `tech`), the responsibilities and the collaborators. It ignores `tech` in
app, `language`, members and constructors, and it normalises sources (the `evals/sample-data/` prefix is dropped and
`.ts` is read as `.cs`). It prints one line per system, with the differences under a failing one, and exits 1 when any
system fails.

## Technology differs from the describe files (on purpose)

The describe files in `examples/org-explorer/describe/` describe the TypeScript twin, so 16 apps have a `tech` of Node.js,
Next.js or React there (MobileBff, WebShop, eight Catalog apps, SmsGateway, EmailGateway, FraudModel, FraudCheck,
PickingApp, EventCollector). The C# sample here is .NET, so those apps say `Technology = ".NET 10"` in `[App]`, which is
true. `check.ts` ignores `tech` for this reason.

For the evals this means: **the code is the source of truth for technology.** An agent and `haya` both read `.NET 10`
from the attributes. Never derive an expected answer about technology (or a `--tech` filter) from the describe files.
`evals/arch-check.ts` reads only describe files, so its tasks must not use `tech`.

## Index

To build the Haya index over every app (one `.sln` per app, as above):

```bash
haya index $(find evals/sample-data -mindepth 3 -name '*.sln')
```

## Writing new sample code

Follow `CONVENTIONS.md`. The short version: each app has an `[assembly: App]` copied from its describe file, annotated
classes keep the describe file's `componentName`, a documented `via` chain is written as one class referencing the next
(never a direct reference to the far end), and each app has 2 to 3 planted facts in its system's `FACTS.md`.
