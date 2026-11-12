# SupplierFeed

Receives the nightly supplier product file and keeps it on disk until the product importer has read it. This service is
deprecated: the new supplier integration pushes events and the SFTP drop will be switched off when the last two
suppliers have moved over.

## What happens to a file

1. It is checked for size and the expected header.
2. Its content is fingerprinted. A file seen before is ignored.
3. Accepted files are kept in the inbox; refused files go to the quarantine shelf.

## Alerts

The delivery watch posts to the feeds channel when nothing has arrived by the expected time. Three refused files in a
row page the on-call person.

## Directories

Paths are configured per environment. Production uses a mounted volume shared with the importer.
