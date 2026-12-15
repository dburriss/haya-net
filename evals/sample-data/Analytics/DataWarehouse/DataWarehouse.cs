using Haya;

[assembly: App(
    Name = "DataWarehouse",
    Description = "Store for analytics data",
    System = "Analytics",
    Repository = "shop/datawarehouse",
    Owner = "Analytics team",
    Technology = "BigQuery",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "analytics", "storage", "pii" })]

namespace Shop.Analytics.DataWarehouse;

/// <summary>The analytics dataset: its tables, partitioning and retention.</summary>
[Responsibility(Description = "Stores events for reporting")]
public class DataWarehouse
{
    public const string Dataset = "analytics";

    public static IReadOnlyList<TableDefinition> Tables { get; } = new[]
    {
        EventsTable.Definition,
        DeadLettersTable.Definition
    };

    public static TableDefinition? Find(string name) => Tables.FirstOrDefault(t => t.Name == name);
}
