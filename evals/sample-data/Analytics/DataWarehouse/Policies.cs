namespace Shop.Analytics.DataWarehouse;

public enum DatasetRole
{
    Reader,
    Writer,
    Admin
}

public sealed record AccessGrant(string Principal, DatasetRole Role, string? Table = null);

/// <summary>Who may touch the dataset. Service accounts write, people read.</summary>
public static class AccessPolicy
{
    public static IReadOnlyList<AccessGrant> Grants { get; } =
    [
        new("sa-event-collector@shop-analytics.iam", DatasetRole.Writer, "events"),
        new("sa-event-collector@shop-analytics.iam", DatasetRole.Writer, "dead_letters"),
        new("sa-reporting-ui@shop-analytics.iam", DatasetRole.Reader),
        new("group:analysts@shop.example", DatasetRole.Reader),
        new("group:analytics-team@shop.example", DatasetRole.Admin)
    ];

    public static bool CanWrite(string principal, string table) =>
        Grants.Any(g => g.Principal == principal && g.Role >= DatasetRole.Writer && (g.Table is null || g.Table == table));
}

/// <summary>Query cost controls enforced per project.</summary>
public static class QuotaPolicy
{
    public const long MaxBytesBilledPerQuery = 50L * 1024 * 1024 * 1024;

    public const int SlotReservation = 200;

    public static readonly TimeSpan QueryTimeout = TimeSpan.FromMinutes(6);

    public static string Describe() => $"{MaxBytesBilledPerQuery / (1024 * 1024 * 1024)} GiB per query, {SlotReservation} slots";
}

public static class RetentionPolicy
{
    // Tables that must never be left without an expiry; the checker below flags them.
    public static IEnumerable<string> MissingExpiry(IEnumerable<TableDefinition> tables) =>
        tables.Where(t => t.PartitionExpiryDays <= 0).Select(t => t.Name);

    public static DateOnly OldestKept(TableDefinition table, DateOnly today) => today.AddDays(-table.PartitionExpiryDays);
}
