namespace Shop.Catalog.CatalogEvents;

public record ConsumerGroupSpec(string GroupId, string Purpose, bool ReadsFromStart);

/// <summary>Consumer groups that are expected to exist. Used by the lag dashboard to know which ones to chart.</summary>
public static class ConsumerGroups
{
    public static IReadOnlyList<ConsumerGroupSpec> Expected { get; } = new[]
    {
        new ConsumerGroupSpec("search-indexer", "Keeps the search index current", ReadsFromStart: true),
        new ConsumerGroupSpec("warehouse-catalog-sync", "Copies product names to the warehouse", ReadsFromStart: false),
        new ConsumerGroupSpec("analytics-products", "Feeds the product dimension", ReadsFromStart: true)
    };

    public static ConsumerGroupSpec? Find(string groupId) => Expected.FirstOrDefault(g => g.GroupId == groupId);
}

public static class SampleMessages
{
    public const string Update = """{ "sku": "TV-OLED-55", "type": "Updated", "name": "55 inch OLED television", "brand": "Lumen", "category": "tv-audio", "description": "..." }""";

    public const string RemovalKey = "TV-LCD-32";
}
