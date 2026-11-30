# OrdersViewDb

A Postgres database holding one denormalised row per order for fast reads. It is filled by the order read model and is
safe to rebuild from the event topic at any time (see `RebuildScript`).

Readers: the storefront account pages, the support tool, analytics. Nobody except the read model writes to it.
