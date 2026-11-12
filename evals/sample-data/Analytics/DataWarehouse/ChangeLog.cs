namespace Shop.Analytics.DataWarehouse;

public sealed record SchemaChange(int Version, string Table, string Statement);

/// <summary>The ordered history of schema changes applied to the dataset.</summary>
public static class SchemaHistory
{
    public static IReadOnlyList<SchemaChange> Changes { get; } =
    [
        new(1, "events", "CREATE TABLE events (event_date DATE NOT NULL, event_type STRING NOT NULL, event_key STRING NOT NULL, occurred_at TIMESTAMP NOT NULL, source STRING NOT NULL, payload JSON) PARTITION BY event_date CLUSTER BY event_type, event_key"),
        new(2, "dead_letters", "CREATE TABLE dead_letters (topic STRING NOT NULL, offset INT64 NOT NULL, payload STRING, parked_on DATE NOT NULL) PARTITION BY parked_on CLUSTER BY topic"),
        new(3, "events", "ALTER TABLE events SET OPTIONS (partition_expiration_days = 400)"),
        new(4, "dead_letters", "ALTER TABLE dead_letters SET OPTIONS (partition_expiration_days = 90)"),
        new(5, "events", "ALTER TABLE events ADD COLUMN IF NOT EXISTS source STRING")
    ];

    public static int Latest => Changes.Max(c => c.Version);

    public static IEnumerable<SchemaChange> Pending(int applied) => Changes.Where(c => c.Version > applied).OrderBy(c => c.Version);
}

[Obsolete("The hourly extract was replaced by the daily_orders view.")]
public static class LegacyExtract
{
    public const string TableName = "events_hourly_extract";

    public static string Sql(DateOnly day) => $"SELECT * FROM {TableName} WHERE day = DATE '{day:yyyy-MM-dd}'";
}
