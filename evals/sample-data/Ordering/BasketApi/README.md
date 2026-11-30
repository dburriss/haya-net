# BasketApi

The service behind the basket page and the mini basket in the header. It keeps each basket as a JSON document in
Redis, asks the pricing service for current unit prices and enforces the basket rules (line counts, unit counts,
currency).

## Running locally

```
dotnet run --project BasketApi
```

You need a Redis on `localhost:6379` and the pricing service (or its stub) on the gRPC target in `appsettings.json`.

## Configuration

All settings live under the `Basket` section. `appsettings.Production.json` overrides the commercial settings;
feature flags are plain booleans and are read at startup, so flipping one needs a restart.

## Operations

- Health: the pricing probe goes degraded when more than a fifth of recent lookups time out.
- Metrics and traces use the `Shop.Ordering.Basket` meter and activity source.
- On-call runbook lives in the Ordering team wiki.
