# CatalogDb

The MongoDB database behind the catalog: one `products` collection. The catalog API reads it, the product importer
writes to it.

## Contents

- `Migrations.cs` lists the schema changes in order. They are applied by hand with mongosh.
- `Validator.cs` has the JSON schema the collection enforces.
- `Deployment.cs` describes the replica sets and the backup policy.

## Notes

Discontinued products are removed by a TTL index some time after they are marked. If you restore a backup, run the
cleanup once afterwards. Prices are stored in cents; the `price` double field was removed in migration 6.
