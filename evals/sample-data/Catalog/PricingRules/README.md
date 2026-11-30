# PricingRules

Holds the price rules: base prices and promotions, each with a validity window. The pricing service reads them over
HTTPS (`GET /rules`); merchandising uploads them with `PUT /rules`.

## Rules in short

- A **base** rule says what a sku costs, in cents.
- A **promotion** rule takes a percentage off while it is valid.
- Two rules of one kind for the same sku may not overlap.

## Uploads

Merchandising sends semicolon separated files with a header line. The loader reports every unreadable line; a file over
the batch limit is refused as a whole. The limit in `appsettings.json` is lower than the default in code, on purpose:
the store has a 10 second command timeout and large batches used to hit it.

## Housekeeping

Rules that ended more than the retention period ago are removed by a background sweeper. The SQL is in `Store.cs`.
