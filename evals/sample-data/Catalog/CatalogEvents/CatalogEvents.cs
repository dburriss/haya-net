using Haya;

[assembly: App(
    Name = "CatalogEvents",
    Description = "Stream of product changes",
    System = "Catalog",
    Repository = "shop/catalogevents",
    Owner = "Catalog team",
    Technology = "Kafka",
    Kind = AppKind.Queue,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "event-driven", "catalog" })]

namespace Shop.Catalog.CatalogEvents;

/// <summary>Contract of the product changes topic: name, key, compaction and change types.</summary>
[Responsibility(Description = "Carries product change events")]
public class CatalogEvents
{
    public const string Topic = "catalog.product-changes.v1";
    public const int Partitions = 6;
    public const string CleanupPolicy = "compact";

    // A removal is a message with the sku as key and no value. Consumers get a day to see it before it is compacted away.
    public static readonly TimeSpan TombstoneKeep = TimeSpan.FromHours(24);

    public static IReadOnlyList<ChangeType> Types { get; } = new[]
    {
        new ChangeType("Updated", "Product data or its category changed"),
        new ChangeType("Discontinued", "Product removed from the catalog")
    };

    // Only the latest change per product matters, so the key is the sku and older messages for it are compacted.
    public static string KeyFor(string sku) => sku;
}
