# ShipmentDb

Postgres schema for shipments. One row per order in `shipments`, plus the scan history and audit trail written by
the services that share it.

## Migrations

Numbered SQL strings in `ShipmentDb.cs`. Add a new one, never change a released one. The state check constraint is
migration 2; a new state therefore needs a migration as well as a code change.

## Retention

Scans are kept for six months, audit rows for a year, carrier bookings for two years. Shipments are kept. See
`Maintenance.cs` for the clean-up script.

## Roles

`tracking_reader`, `shipment_api` and `carrier_gateway` each get only the privileges their service needs.
