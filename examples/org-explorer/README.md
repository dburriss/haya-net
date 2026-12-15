# Org-wide explorer example

Nine systems of an imaginary company (Storefront, Ordering, Billing, Catalog, Warehouse, Shipping, Notifications, Identity
and Analytics) shown as one graph, with the users of its apps (`user: true`, as `User` declares them): people (a customer of
the storefront, a picker in the warehouse, an analyst), a mobile app (the shopper app), and AI agents (a support agent that
issues refunds, a reporting agent, and a partner's shopping assistant), each with its own `kind` (`Person`, `MobileApp`, `Agent`). It is too big for a readable level 2 Mermaid diagram, which is what the
[interactive explorer](https://dburriss.github.io/haya-net/) (a page of the generated site) is for.

Each team publishes the describe file for its own system (`haya describe -o describe/orders.yaml Orders/Orders.sln` in its
repository). Someone merges them centrally: [describe/](describe) holds one file per system, and a single `haya diagram`
run reads them all. The files are **generated from real code**: the C# organisation in [`evals/sample-data`](../../evals/sample-data)
(the same nine systems and 50 apps, about 27,000 lines, one solution per system) is described by
[`generate-describe.sh`](generate-describe.sh), so every flow, link and metric in the example is what the Haya tool finds
in code, and can be reproduced. Never edit a file in `describe/` by hand: change the code (attributes such as `Tags`, `Responsibilities`, `User`
and `System`, or the classes) and run the script again. The sample data is shared with the
[agent evals](../../evals/README.md), which is why it lives there; changes to it must keep those checks passing (see its README). JSON and YAML are mixed on purpose, since teams pick their own; both are read in one call.
Ordering, Billing and Catalog published theirs with `haya describe --detail members`, so their files also hold each class's
constructors, public members and dependencies on the app's other classes (a `components` array per app). A dependency's
`via` names the unannotated classes and interfaces in between, as the analyser would find them in the code. The other teams did not, and a merge of both kinds is fine.
Every app's code is C# (`.cs`): the generated files describe the .NET organisation, so the apps that were Node.js, Next.js or React in earlier versions of
this example say `.NET 10` (the TypeScript analyser has its own examples, `examples/typescript` and `examples/ts-multisystem`).

Every app also has code metrics (`describe --metrics`: lines, cyclomatic and cognitive complexity), so the site's lists carry the metric
columns, the overview a Code summary, and the explorer can colour systems and apps by **Density**, **Worst** or **Size**
([ADR038](../../docs/adr/ADR038-code-metrics.md)). The numbers are measured (`describe --metrics`) over the sample code, so a class's figures fit inside its app's,
and an app's inside its system's. The members-detail files (Ordering, Billing, Catalog) also give each class its own metrics; the others are at apps
detail, so only their apps and systems have them. Ordering and Billing show the multi-app case: each was analysed with a project shared by several of its
apps (`Ordering/Common`, `Billing/Contracts`), so those apps have a `shared` block listing the shared types they reach (`Money` is in three Ordering apps and counted
once in Ordering; `Address` is in two) and the code nobody reaches (`LegacyPricingRules`, `DraftInvoiceTemplate`), which the site states as `Unplaced`. The analyser graphs classes, structs, records and interfaces, so an enum
(`OrderStatus`) in a shared project is not listed. The site is built from these
files alone, which is what [ADR039](../../docs/adr/ADR039-describe-carries-system-metrics.md) makes possible. After regenerating, run
`bun examples/org-explorer/check-metrics.ts` to check that they still add up.

The live site (`haya site generate`, with the explorer at `/explorer/`) is built in CI from this folder (`.github/workflows/pages.yml`) on every push to `main` that touches `src/` or
here. For the how-to, see [Document several systems together](../../docs/how-to/document-multiple-systems.md).

## Run it

```bash
./generate-describe.sh   # only after changing the code in evals/sample-data: rewrites describe/ from it
./generate.sh
```

It builds `Haya.Tool` and writes `output/explorer.html` (git-ignored; open it in a browser), plus the static
`system.mermaid` and `containers.mermaid` for comparison.

With [mise](https://mise.jdx.dev), from anywhere in the repository:

```bash
mise run org-explorer:generate   # same as ./generate.sh
mise run org-explorer:open       # opens output/explorer.html in your default browser
```

## What to try

- Open **Catalog**: double-click it to open the system into its apps.
- Search for `pci` to find what handles card data: the `PaymentsApi` and `PaymentGateway` apps in Billing and the `PaymentsApi` class. Type `#pii` to look only at tags: it finds the apps that hold personal data, across Identity, Ordering, Shipping and more. Click a tag chip in an app's panel to search for it.
- Search for `legacy` to reveal the hidden `LegacyErp` app and what talks to it.
- Double-click **OrderService** (in Ordering) to open it into its classes, then click the `OrderService` class: its panel
  shows the **Constructor**, the client classes it **Depends on** (click one to select it; the dashed lines between the
  opened classes are the same dependencies), the classes it is **Used by** and its **Members**.
- Double-click **CheckoutApi** (in Ordering) and click the `CheckoutApi` class: **Depends on** shows `PaymentsApiClient`
  *via CheckoutHandler → IPaymentPort*, a chain through classes without a Haya attribute (an interface among them). The other
  chains are on `OrderService` (via `PricingCalculator`, and via the `IStockReservations` interface), `PaymentGateway`
  (Stripe and Visa clients via `CardRouter`), `InvoiceWorker` (via `InvoiceMailer`) and, three deep, `CatalogApi` in Catalog
  (`StockLevelsClient` via `ProductQuery → AvailabilityService`). See
  [ADR018](../../docs/adr/ADR018-component-dependencies.md).
- Select **Customer** (a person outside the organisation, dashed) to see the apps it uses; double-click to show them.
- Switch a **Kind**, **Tier** or **Lifecycle** filter off and watch matching apps fade.
- Use **Colour by** → **Density** to colour the systems by cognitive complexity per 100 lines of code: Billing, Ordering and Storefront stand out. Select **Ordering** to see its Code Metrics, then **OrderService**, which reaches all three shared types of the system.
- Open the **Systems** page of the site: `Unplaced: 2 types, 248 lines of code, in shared projects that no app reaches`.
- Press **/** to jump to search, and **r** to reset the view.
