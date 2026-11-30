namespace Shop.Storefront.ContentDb;

public record Migration(int Version, string Name, string Sql);

public static class MigrationRunner
{
    public static IEnumerable<Migration> Pending(int appliedVersion) =>
        ContentDb.Migrations.Where(m => m.Version > appliedVersion).OrderBy(m => m.Version);

    public static void EnsureContiguous(IEnumerable<Migration> migrations)
    {
        var expected = 1;
        foreach (var m in migrations.OrderBy(m => m.Version))
        {
            if (m.Version != expected++)
                throw new InvalidOperationException($"Migration {m.Version} breaks the sequence at {expected - 1}");
        }
    }
}
