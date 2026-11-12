# PricingService

Works out what a product costs right now. The catalog API calls it with a list of skus and gets back one price per sku
that has an active base price.

## How a price is made

1. The active base rule for the sku (the newest one that has started).
2. Promotions that run at the same moment are added up and capped.
3. The result is rounded to whole cents.

Rules are not stored here. They are loaded from the pricing rules service and kept in memory for a short while.

## Operating notes

- Currency conversion uses the static rates in configuration, not a live feed. Finance updates them on the first of the month.
- Price history is written by a separate export job; the SQL for it lives in `Audit.cs`.
- `appsettings.Production.json` shortens the request timeout: the callers have their own deadline and we would rather fail fast.
