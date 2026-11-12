# ReportingUi

The reporting site the business uses to look at sales and catalogue numbers. Dashboards are lists of tiles; each tile
is one SQL query against the analytics warehouse.

## Adding a dashboard

Add a `DashboardDefinition` in `Dashboards.cs`. Queries go through `SqlGuard`, so they must be read-only. Open the
site as an analyst to check it renders.

## Configuration

`appsettings.json` holds the defaults for development; `appsettings.Production.json` overrides them in production.
Digest e-mails are sent once a day after the configured hour (UTC).

## Exports

Tiles can be downloaded as CSV. Very large results are cut off and the file ends with a marker line.
