# StockReservation

Holds stock for an order while it is being paid for and gives it back when the order is cancelled or the hold runs out.

## Layout

- `StockReservation.cs`: the reserve and release operations.
- `Domain.cs`, `Queries.cs`: hold lengths and the SQL they run.
- `Handlers.cs`: request limits and hold extension.
- `Jobs.cs`: the sweeper that looks for holds that outlived their expiry.

## Configuration

All limits come from the `Reservations` section. `appsettings.Production.json` raises the per-order line limit and
makes the sweeper run twice as often with a longer grace period.

The dry-run flag keeps the sweeper from releasing anything: it is on in the default settings so that a laptop pointed at a
shared database cannot free real stock.

## Operational notes

- Holds are all-or-nothing per order. A repeated request replaces the first hold.
- A hold that has expired is only released after the grace period; see `HoldSweeper`.
- The `open-holds` probe warns when many holds are open at once.
