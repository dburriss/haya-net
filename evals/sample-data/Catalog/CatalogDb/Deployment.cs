namespace Shop.Catalog.CatalogDb;

public record ReplicaSetSettings(string Name, int Members, string ReadPreference, string WriteConcern);

public static class Deployment
{
    public static ReplicaSetSettings Production { get; } = new("rs-catalog", 3, "secondaryPreferred", "majority");

    public static ReplicaSetSettings Staging { get; } = new("rs-catalog-stg", 1, "primary", "1");
}

public record BackupPolicy(TimeSpan Every, int KeepDaily, int KeepWeekly, int KeepMonthly);

public static class Backups
{
    public static BackupPolicy Nightly { get; } = new(TimeSpan.FromDays(1), KeepDaily: 7, KeepWeekly: 4, KeepMonthly: 6);

    // The discontinued TTL means a restored backup can hold products the live database has already forgotten.
    public static string RestoreNote => "Run the TTL monitor once after a restore so old discontinued products are removed again.";
}
