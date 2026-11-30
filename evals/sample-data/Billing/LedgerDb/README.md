# LedgerDb

PostgreSQL schema behind the ledger. One row per entry line, written by the ledger service and never changed afterwards.

## Layout

- `ledger_entries`: the entries. Primary key `(reference, line_no)`.
- `accounts`: the chart of accounts, seeded from `AccountSeeds`.
- `v_account_balance`, `v_order_ledger`, `v_daily_postings`: read views for finance.
- `schema_history`: which migrations have run, with checksums.

## Roles

`ledger_app` inserts and reads, `ledger_reader` only reads, `ledger_owner` owns the objects and runs migrations.

## Housekeeping

Monthly partitions are created three months ahead. Rows are kept ten years. Backups every six hours.
