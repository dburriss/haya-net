# StockDb

Postgres schema for warehouse stock: one row per product in `stock_items`, one row per held product per order in
`stock_reservations`.

## Migrations

Migrations are plain SQL strings in `StockDb.cs`, numbered from 1 without gaps. The migration runner applies everything above the
version stored in `schema_version`. Never edit a migration that has been released: add a new one.

## Roles

- `stock_reader` is used by the read-only services.
- `stock_writer` is used by the reservation service.
- `stock_owner` owns the schema and runs migrations.

## Views

`v_stock_free`, `v_open_reservations` and `v_stale_reservations` are what dashboards use. They are defined in `Views.cs`.

## Maintenance

Vacuum runs every 6 hours on reservations and daily on items. The expiry index is rebuilt weekly.
