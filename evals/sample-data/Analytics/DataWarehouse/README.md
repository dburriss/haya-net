# DataWarehouse

Definition of the BigQuery dataset behind the shop's reporting.

- `Schema.cs`: tables, partitioning and clustering.
- `Views.cs`: the views reports read from.
- `Policies.cs`: access, quota and retention rules.
- `ChangeLog.cs`: ordered schema changes. Add a new version rather than editing an old one.

The dev dataset is recreated from this history; production is changed through reviewed pull requests only.
