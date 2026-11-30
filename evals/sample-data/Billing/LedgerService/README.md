# LedgerService

Double-entry ledger for the shop. Other Billing services post entries over gRPC (`billing.Ledger/PostEntry`); finance
reads them back per order (`billing.Ledger/EntriesFor`).

## Rules in short

- An entry has at least two lines, positive amounts and accounts from the chart; debits equal credits.
- Entries are stored in `ledger_entries` and never changed. Corrections are new entries.
- Months close a few days after month end (`Ledger:PeriodGraceDays`); the setting differs per environment.

## Jobs

- `MonthEndJob` produces the trial balance for a month.
- `ArchiveJob` plans which old references move to cold storage (`Archive` section).

## Configuration

`appsettings.json` has development values; `appsettings.Production.json` overrides them. Feature flags are under `Features`.
