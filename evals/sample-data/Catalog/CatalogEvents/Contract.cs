namespace Shop.Catalog.CatalogEvents;

public record TopicConfig(string Name, int Partitions, int ReplicationFactor, IReadOnlyDictionary<string, string> Settings);

/// <summary>Topic settings as they are applied with the Kafka admin tooling.</summary>
public static class TopicConfigs
{
    public static TopicConfig ProductChanges { get; } = new(
        CatalogEvents.Topic,
        CatalogEvents.Partitions,
        ReplicationFactor: 3,
        new Dictionary<string, string>
        {
            ["cleanup.policy"] = CatalogEvents.CleanupPolicy,
            ["delete.retention.ms"] = ((long)CatalogEvents.TombstoneKeep.TotalMilliseconds).ToString(),
            ["min.insync.replicas"] = "2",
            ["segment.ms"] = "86400000"
        });

    public static TopicConfig DeadLetter { get; } = new(
        "catalog.product-changes.dlq",
        Partitions: 1,
        ReplicationFactor: 3,
        new Dictionary<string, string>
        {
            ["cleanup.policy"] = "delete",
            // Parked messages are looked at by a person, usually within days.
            ["retention.ms"] = ((long)TimeSpan.FromDays(14).TotalMilliseconds).ToString()
        });
}
