# WebShop

The customer-facing web shop. Server-rendered pages for browsing, searching, the basket and checkout.

## Running locally

```bash
dotnet run --project WebShop.csproj
```

Upstream addresses live in `appsettings.json`; point them at the shared test environment or at local stubs.

## Layout

- `WebShop.cs`: the entry class and the clients for the services it calls.
- `Domain.cs`, `Validation.cs`: session rules and paging/search rules.
- `Validators.cs`: input checks for the basket, payment and address forms.
- `Resilience.cs`: retry, circuit state, the nightly price refresh and the session sweeper.
- `Events.cs`: browsing events, batched before they are sent.
- `Health.cs`, `Telemetry.cs`: probes and metrics.
- `Endpoints.cs`: route handlers.

## Flags

Flags are read from `WebShop:Flags`. A flag missing from configuration falls back to the default in `FeatureGate`.

## On call

Health is at `/health`. Slow pages are usually the search upstream; check the `webshop.upstream.seconds` histogram first.
