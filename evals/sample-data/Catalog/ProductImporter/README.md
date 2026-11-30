# ProductImporter

Nightly job that reads the supplier's product CSV over SFTP and upserts the products into the catalog database. It is
deprecated and will go away together with the supplier feed service.

## Steps

1. Read the feed text.
2. Parse it. If too many lines are unreadable the whole file is dropped: that normally means the supplier changed layout.
3. Compare each price with the stored one; implausible jumps are held for a person.
4. Upsert everything else.

## Operations

- Feeds and run time are in `appsettings.json`. Production runs a little later, after the supplier's own export has finished.
- Held prices wait in `HoldQueue` for a limited time; after that they are dropped and the next feed decides again.
- Supplier categories are translated by `CategoryMap`. Add a line there when a supplier introduces a new one.
