namespace Shop.Billing.LedgerDb;

public record Migration(int Version, string Name, string Sql);

public static class MigrationPlanner
{
    public static IEnumerable<Migration> Pending(int appliedVersion) =>
        LedgerDb.Migrations.Where(m => m.Version > appliedVersion).OrderBy(m => m.Version);
}
