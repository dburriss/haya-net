# OrderService

Owns the order lifecycle: placing an order from a priced basket, holding stock for it, cancelling it, and telling the
rest of the company about both through the order events topic.

## Data

Orders live in the `orders` Postgres database (`orders`, `order_lines`, `order_requests`). The request key table makes
placing an order idempotent for a given basket.

## Background work

A sweep runs every few minutes and cancels orders that were placed but never paid. The grace period and the sweep
interval are in `appsettings.json`; check the production overrides before assuming a value.

## Local development

```
dotnet run --project OrderService
```

Needs Postgres, Kafka and the stock reservation service; docker-compose files for the first two are in the team repo.
