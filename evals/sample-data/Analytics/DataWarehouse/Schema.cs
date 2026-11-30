namespace Shop.Analytics.DataWarehouse;

public sealed record ColumnDefinition(string Name, string Type, bool Required = false);

public sealed record TableDefinition(
    string Name,
    string PartitionColumn,
    IReadOnlyList<string> ClusterColumns,
    IReadOnlyList<ColumnDefinition> Columns,
    int PartitionExpiryDays);

public static class EventsTable
{
    // Raw events are dropped with their partition after this many days. Reports read at most 13 months back.
    public const int PartitionExpiryDays = 400;

    public static TableDefinition Definition { get; } = new(
        Name: "events",
        PartitionColumn: "event_date",
        ClusterColumns: ["event_type", "event_key"],
        Columns:
        [
            new ColumnDefinition("event_date", "DATE", Required: true),
            new ColumnDefinition("event_type", "STRING", Required: true),
            new ColumnDefinition("event_key", "STRING", Required: true),
            new ColumnDefinition("occurred_at", "TIMESTAMP", Required: true),
            new ColumnDefinition("source", "STRING", Required: true),
            new ColumnDefinition("payload", "JSON")
        ],
        PartitionExpiryDays: PartitionExpiryDays);
}

public static class DeadLettersTable
{
    public static TableDefinition Definition { get; } = new(
        Name: "dead_letters",
        PartitionColumn: "parked_on",
        ClusterColumns: ["topic"],
        Columns:
        [
            new ColumnDefinition("topic", "STRING", Required: true),
            new ColumnDefinition("offset", "INT64", Required: true),
            new ColumnDefinition("payload", "STRING"),
            new ColumnDefinition("parked_on", "DATE", Required: true)
        ],
        PartitionExpiryDays: 90);
}
