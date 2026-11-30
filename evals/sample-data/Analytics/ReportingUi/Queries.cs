namespace Shop.Analytics.ReportingUi;

/// <summary>Saved queries behind the ad-hoc report page, kept as SQL text next to a title.</summary>
public static class SavedQueries
{
    public const string TopEventTypes =
        "SELECT event_type, COUNT(*) AS n FROM analytics.events WHERE event_date >= CURRENT_DATE() - 30 GROUP BY event_type ORDER BY n DESC LIMIT 20";

    public const string DeadLetterBacklog =
        "SELECT topic, COUNT(*) AS parked FROM analytics.dead_letters GROUP BY topic";

    public const string OrdersByHour =
        "SELECT EXTRACT(HOUR FROM occurred_at) AS hour, COUNT(*) AS orders FROM analytics.events WHERE event_type = 'OrderPlaced' AND event_date = CURRENT_DATE() GROUP BY hour ORDER BY hour";

    public static IReadOnlyList<DashboardTile> All { get; } =
    [
        new DashboardTile("Top event types", TopEventTypes),
        new DashboardTile("Dead letter backlog", DeadLetterBacklog),
        new DashboardTile("Orders by hour", OrdersByHour)
    ];
}

public static class QueryText
{
    public static string Fingerprint(string sql) =>
        string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    public static string Label(DashboardTile tile) => $"{tile.Title} ({Fingerprint(tile.Sql).Length} chars)";
}
