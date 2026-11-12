namespace Shop.Shipping.ShipmentDb;

public record Migration(int Version, string Name, string Sql);

public static class MigrationPlanner
{
    public static IEnumerable<Migration> Pending(int appliedVersion) =>
        ShipmentDb.Migrations.Where(m => m.Version > appliedVersion).OrderBy(m => m.Version);

    public static IReadOnlyList<string> Describe(IEnumerable<Migration> migrations) =>
        migrations.OrderBy(m => m.Version).Select(m => $"{m.Version:000} {m.Name}").ToList();

    public static bool NeedsUpgrade(int appliedVersion) =>
        appliedVersion < ShipmentDb.CurrentVersion;
}
