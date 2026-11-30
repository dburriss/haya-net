# ImageStore

The S3 bucket for product pictures. Originals are uploaded by the content team; the image service writes the resized
variants next to them.

- `originals/` is kept, with old versions retained for a year.
- `variants/` can be rebuilt at any time, so lifecycle rules remove it after a while.

`Policies.cs` has the bucket and CORS settings, `Keys.cs` the key layout and `Inventory.cs` the usage report.
