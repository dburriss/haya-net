namespace Shop.Warehouse.StockDb;

public record MaintenanceTask(string Name, string Sql, TimeSpan Every);

/// <summary>Housekeeping the database owners schedule from cron. Nothing here changes stock figures.</summary>
public static class StockMaintenance
{
    public static IReadOnlyList<MaintenanceTask> Tasks { get; } = new[]
    {
        new MaintenanceTask("vacuum reservations", "vacuum (analyze) stock_reservations;", TimeSpan.FromHours(6)),
        new MaintenanceTask("vacuum items", "vacuum (analyze) stock_items;", TimeSpan.FromDays(1)),
        new MaintenanceTask("reindex expiry", "reindex index concurrently ix_reservations_expiry;", TimeSpan.FromDays(7)),
    };

    public static IEnumerable<MaintenanceTask> Due(IReadOnlyDictionary<string, DateTimeOffset> lastRun, DateTimeOffset now) =>
        Tasks.Where(t => !lastRun.TryGetValue(t.Name, out var last) || now - last >= t.Every);
}

public static class StockRoles
{
    public const string Reader = "stock_reader";
    public const string Writer = "stock_writer";
    public const string Owner = "stock_owner";

    public static string GrantsFor(string role) => role switch
    {
        Reader => "grant select on stock_items, stock_reservations to stock_reader;",
        Writer => "grant select, insert, update, delete on stock_items, stock_reservations to stock_writer;",
        Owner => "grant all on all tables in schema public to stock_owner;",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown database role")
    };
}
