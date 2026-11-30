namespace Shop.Analytics.ReportingUi;

public sealed record DashboardTile(string Title, string Sql);

public sealed record DashboardDefinition(string Id, string Title, IReadOnlyList<DashboardTile> Tiles);

public sealed record TileResult(string Title, string Status, IReadOnlyList<IDictionary<string, object?>> Rows)
{
    public static TileResult From(DashboardTile tile, IReadOnlyList<IDictionary<string, object?>>? rows) =>
        rows is null
            ? new TileResult(tile.Title, "Data delayed", [])
            : new TileResult(tile.Title, "Ready", rows);
}

public sealed record DashboardView(string Title, IReadOnlyList<TileResult> Tiles, DateTimeOffset RenderedAt);

public static class Dashboards
{
    private static readonly IReadOnlyList<DashboardDefinition> All =
    [
        new DashboardDefinition("sales-daily", "Daily sales",
        [
            new DashboardTile("Orders yesterday",
                "SELECT COUNT(*) AS orders FROM analytics.events WHERE event_type = 'OrderPlaced' AND event_date = CURRENT_DATE() - 1"),
            new DashboardTile("Cancellations yesterday",
                "SELECT COUNT(*) AS cancelled FROM analytics.events WHERE event_type = 'OrderCancelled' AND event_date = CURRENT_DATE() - 1")
        ]),
        new DashboardDefinition("catalog-health", "Catalogue changes",
        [
            new DashboardTile("Changes this week",
                "SELECT event_type, COUNT(*) AS changes FROM analytics.events WHERE source = 'catalog' AND event_date >= CURRENT_DATE() - 7 GROUP BY event_type")
        ])
    ];

    public static DashboardDefinition? Find(string id) => All.FirstOrDefault(d => d.Id == id);
}

public sealed class DashboardCache(TimeSpan ttl)
{
    private readonly Dictionary<string, (DashboardView View, DateTimeOffset Stored)> _entries = new();

    public DashboardView? Get(string id, DateTimeOffset now) =>
        _entries.TryGetValue(id, out var entry) && now - entry.Stored < ttl ? entry.View : null;

    public void Put(string id, DashboardView view, DateTimeOffset now) => _entries[id] = (view, now);
}
