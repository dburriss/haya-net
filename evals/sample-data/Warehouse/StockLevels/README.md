# StockLevels

Read-only service that tells the storefront and the picking floor how many units of a product can be sold right now.

## Running locally

```bash
dotnet run --project StockLevels.csproj
```

It needs a Postgres with the `stock_items` table (see the StockDb repository). Connection settings live in
`appsettings.json`; production overrides are in `appsettings.Production.json`.

## Notes

- Counts are `on_hand - reserved`; they are never negative in a reply.
- The warm-up job re-reads the most moved SKUs every few seconds so catalog pages stay fast.
- Batch size and command timeout differ between environments on purpose: production reads from the replica.
- SKUs that start with `SMP-` are warehouse sample stock and are left out of every report.
- Probes: `stock-source` (database canary) and `warmup` (consecutive failures of the refresh loop).

## Support

#warehouse-dev on Slack. On call rotation: Warehouse team.

## Stock status

An item is reported as `Low` when fewer than 10 units are available, and as `Out` at zero. The catalog shows a "last few
left" badge for `Low`.
