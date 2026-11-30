namespace Shop.Warehouse.StockDb;

public record Migration(int Version, string Name, string Sql);

public static class MigrationPlanner
{
    public static IEnumerable<Migration> Pending(int appliedVersion) =>
        StockDb.Migrations.Where(m => m.Version > appliedVersion).OrderBy(m => m.Version);

    public static void EnsureContiguous(IEnumerable<Migration> migrations)
    {
        var expected = 1;
        foreach (var migration in migrations.OrderBy(m => m.Version))
        {
            if (migration.Version != expected++)
                throw new InvalidOperationException($"Migration {migration.Version} is out of order, expected {expected - 1}");
        }
    }

    public static bool NeedsUpgrade(int appliedVersion) =>
        appliedVersion < StockDb.CurrentVersion;
}
