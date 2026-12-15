# Sample data conventions

Brief for agents writing a system's C# sample code. The reference implementation is `Ordering/`: copy its shape.

Goal: realistic C# that matches the org-explorer architecture (`examples/org-explorer/describe/<system>.*`), so that a
later PoC can index it with Haya and measure whether a coding agent answers code and architecture questions better. The
code must be plausible, navigable and searchable: real domain logic with small, sensible method bodies. No empty stubs.

## Layout

```
evals/sample-data/
  Directory.Build.props        net10.0, nullable, implicit usings, refs to Haya and Stubs (do not edit)
  Stubs/                       fake vendor types (see below)
  <System>/
    <System>.sln               every app of the system, for `dotnet build`
    FACTS.md                   planted facts (see below)
    <AppName>/
      <AppName>.csproj         `<Project Sdk="Microsoft.NET.Sdk" />` and nothing else
      <AppName>.sln            ONLY this app (see "One solution is one app")
      <AppName>.cs             [assembly: App], the annotated classes, the main logic
      Domain.cs, Validation.cs, Contracts.cs, ...   2-5 files in total
```

Create the csproj as exactly `<Project Sdk="Microsoft.NET.Sdk" />`: the props file adds the target framework and the
references. Create solutions with `dotnet new sln -n <Name> --format sln` (the default is `.slnx`, which Haya's snapshot
tool may not read) and add projects with `dotnet sln <Name>.sln add --include-references false <path>`, otherwise Haya
and Stubs end up in the solution.

## Namespaces

`Shop.<System>.<AppName>`, file-scoped. Example: `namespace Shop.Ordering.CheckoutApi;`. Two apps may define a type with the
same name (both CheckoutApi and ReturnsApi have an `OrderServiceClient`): the namespaces keep them apart. Put
`[assembly: App(...)]` before the namespace line in `<AppName>.cs`.

## Mapping a describe file onto a project

For each app in `examples/org-explorer/describe/<system>.*`:

- **`[assembly: App]`** in `<AppName>.cs` with every field from the describe file's `app`: `Name`, `Description`,
  `System`, `Repository`, `Owner`, `Technology` (the describe `tech`), `Kind = AppKind.X`, `Lifecycle`, `Tier` (a string).
  Apps that were `Node.js`, `React` or other JavaScript become a .NET value such as `".NET 10"`. Keep non-code techs
  (`Redis`, `PostgreSQL`, `Kafka`, ...) as they are for data apps, and keep odd values (`.NET 8` for ReturnsApi) too.
  If an app has a `language` of typescript, write it as C# anyway.
- **Annotated classes** keep exactly the describe file's `componentName`. Their file is the `componentSource` path made
  relative under the system dir: `Ordering/BasketApi/BasketApi.cs` is `evals/sample-data/Ordering/BasketApi/BasketApi.cs`.
  All annotated classes of an app sit in that one file; unannotated types go in the other files.
- **Responsibilities and collaborators are copied exactly**: `Direction`, `Technology` (describe `tech`), `Protocol`,
  `DataDescription`, `Description`, `Name`, `System`, `Relationship`, `Repository`, `Owner`, `Kind` (a user: `[User("<name>", ...)]` with the same, minus `Direction`, `System` and `Kind`). Write all of them
  explicitly. Leave out `Repository`/`Owner` where the describe value is `''`. Several `responsibilities` entries become
  several `[Responsibility]` attributes on the same class. A collaborator class is the `componentName` (`XxxClient`) with a
  constructor taking the vendor type from the describe file's `constructors` when it has one (`HttpClient`,
  `GrpcChannel`, `NpgsqlDataSource`, `IConnectionMultiplexer`, `IProducer`/`IConsumer<string,string>`).
- **Users** (`user: true`, `kind: Person`) are annotated classes too, with `[User("<name>", ...)]`: `Direction`, `Name` and `Kind` are left out (a user is upstream and a person by default).
- **Database and queue apps** (`kind: Database` or `Queue`) are a small project: a class named as the describe file's
  `componentName` carrying the `[Responsibility]` and the `[App]`, holding a schema, migrations, a keyspace or a topic
  contract (see `OrdersDb`, `OrderEvents`, `BasketCache`, `OrdersViewDb`). 2 files, about 50-70 lines.
- **A documented `via` chain** (a `dependencies` entry whose `via` is not empty) is reproduced like this:
  the annotated class references ONLY the first unannotated class, which references the next, and so on. The annotated
  class must NOT also reference the far class directly (no field, parameter, `new`, static call, `nameof`, ...), or the
  chain collapses to a direct dependency. When the chain goes through an interface, the annotated far class implements it
  (`PaymentsApiClient : IPaymentPort`): Haya reaches an interface by use and then every implementer, so the result is
  `via: [CheckoutHandler, IPaymentPort]` and not longer. The implementer must be the annotated class itself, not an
  unannotated adapter, or the adapter's name is added to `via`. Direct dependencies (`via: []`) are the annotated class
  taking the client in its constructor and calling it.

Dependencies are computed between ALL annotated classes of one app, so keep the clients independent: a client class
must not reference another annotated class, and an unannotated class reachable from an annotated one must not reference
annotated classes except where the chain is documented. Do not add composition roots, DI registrations or
`Program.cs` classes that `new` everything up: nothing needs them and they would create edges.

## Gotchas

1. **Per-app solutions are for the evals' index.** (Haya now describes one app per project with `[assembly: App]`, so a system solution describes all of its apps, which is how the org-explorer describe files are generated; see README.) Older note: the tool used to describe a solution as a single app (it read the first `[App]` and merged all
   annotated classes into it). So each app has its own `<AppName>/<AppName>.sln`, and `<System>/<System>.sln` exists only
   for `dotnet build`. Never run `describe` on the system solution and expect one app per project. The tool also does not
   accept a `.csproj`.
2. **Haya is an F# project** (`src/Haya/Haya.fsproj`, not csproj). Building any sample project builds it (and writes under
   `src/Haya/bin|obj|nupkg`, which are git-ignored). Do not touch `src/`.
3. **`Directory.Build.props` does not import the repo-root one** on purpose (it only sets package version/notes).
4. **Stubs.** Every file in `Stubs/` starts with `// <auto-generated>` (line 1) and then `#nullable enable`. Haya's type
   graph skips such files, so vendor types are never graph nodes and never appear in `dependencies` or `via`. If you need
   a vendor type that is missing, add a new tiny file to `Stubs/` (real namespace, only the members you call, same two
   header lines, never edit another system's usage). `HttpClient`, `System.Net.Mail`, `System.Text.Json` and other BCL types are used directly.
   Existing stubs: Npgsql (`NpgsqlDataSource`, `NpgsqlCommand`, `NpgsqlDataReader`, `NpgsqlParameter`), `Grpc.Net.Client.GrpcChannel`
   (`UnaryAsync`), Confluent.Kafka (`IProducer`, `IConsumer`, `Message`, `ConsumeResult`), StackExchange.Redis
   (`IConnectionMultiplexer`, `IDatabase`), `Amazon.S3.IAmazonS3`, `Azure.Storage.Blobs.BlobContainerClient`,
   `Elastic.Clients.Elasticsearch.ElasticsearchClient`, `MailKit.Net.Smtp.SmtpClient`, `Twilio.Rest.Api.SmsClient`,
   `Google.Cloud.BigQuery.V2.BigQueryClient`. Stub methods return completed tasks and defaults; the sample code is never run.
5. **Types the graph sees** are every class, struct, record and interface in the app's C# source, in any file. Nested
   types belong to their outer type. Two unannotated classes with the same name in one app confuse the walk: keep type
   names unique within an app.
6. **Do not add `using` aliases or global usings for annotated types across apps**: projects are independent and never
   reference each other.
7. **Warnings.** Build with no warnings (`dotnet build <System>/<System>.sln`). Nullable is on: initialise properties
   (`= ""`, `= new()`), use `?` where null is meant.
8. **No TODOs, no placeholder methods** (`throw new NotImplementedException()`), no comments that explain the exercise.
   Comments only where a human would write one (usually the reason behind a rule: they make good facts).
9. Do not touch `src/`, `tests/` or another system's folder.

## Facts

Each app gets 2-3 facts (one for a database/queue app): a rule, a limit, a retry, a rounding mode, a validation, a feature
toggle, a status transition. A fact must be real logic that answers a plausible "where/how does the code do X" question,
and its exact wording must NOT be guessable from class or method names. Some facts should have a vocabulary mismatch with
the question (the question says "different products", the code says `MaxDistinctSkus`; the question says "slow", the code
says `Deadline`/`Stale`). Do not put the answer in a type name.

Record them in `evals/sample-data/<System>/FACTS.md` as a table with these columns, as in `Ordering/FACTS.md`:

`id | question | answer | file:line | class.member`

Ids are `<3 letter system>-NN` (`ORD-01`). Take the line number after the code is final (`grep -n`); paths are relative to
the system folder.

## Size

About 150-400 lines per code app across 2-5 files, 6-15 types per app (records, DTOs, validators, mappers, repositories,
options, enums, unannotated services). Data apps are about 50-70 lines. Code compiles and reads like production code.
Include a few unannotated services in the middle of the code, with small bodies and constructor injection.
`Ordering` is the size reference: BasketApi 247 lines, CheckoutApi 259, OrderService 344.

## Verification

From the repo root. The Haya tool snapshot is at the scratchpad path the coordinator gives you; do not build `src/`.

```bash
# 1. builds with no errors, ideally no warnings
dotnet build evals/sample-data/<System>/<System>.sln

# 2. describe each app on its own solution and compare with the org-explorer file
dotnet <scratchpad>/haya-tool/Haya.Tool.dll describe -d members -f yaml -o <scratchpad>/<app>.yaml \
    evals/sample-data/<System>/<AppName>/<AppName>.sln      # positional path goes last
```

Compare, per app: the `app` block (except `tech` for converted apps), `responsibilities`, `collaborators` (all fields),
each component's name and `dependencies` with `via`. Expected differences: `componentSource` carries the
`evals/sample-data/` prefix; `constructors`/`members` differ; data apps have a component for their schema class. Also check
that no vendor (Stubs) type appears as a dependency or in a `via`. The `components` list in the describe file only
holds the annotated classes plus those with dependencies; compare names that exist there.
If the describe file is not `--detail members`, there are no `dependencies` to compare: just match the app block, responsibilities and
collaborators.
