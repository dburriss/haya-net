namespace Shop.Analytics.DataWarehouse;

public sealed record ViewDefinition(string Name, string Description, string Sql);

/// <summary>Views that reports query instead of the raw tables.</summary>
public static class Views
{
    public static ViewDefinition DailyOrders { get; } = new(
        "daily_orders",
        "Orders placed, cancelled and returned per day",
        """
        SELECT event_date,
               COUNTIF(event_type = 'OrderPlaced') AS placed,
               COUNTIF(event_type = 'OrderCancelled') AS cancelled,
               COUNTIF(event_type = 'OrderReturned') AS returned
        FROM analytics.events
        WHERE source = 'ordering'
        GROUP BY event_date
        """);

    public static ViewDefinition CatalogChurn { get; } = new(
        "catalog_churn",
        "Product changes per week",
        """
        SELECT DATE_TRUNC(event_date, WEEK) AS week, event_type, COUNT(*) AS changes
        FROM analytics.events
        WHERE source = 'catalog'
        GROUP BY week, event_type
        """);

    public static ViewDefinition DeadLetterBacklog { get; } = new(
        "dead_letter_backlog",
        "Messages parked and not yet replayed",
        """
        SELECT topic, COUNT(*) AS parked, MIN(parked_on) AS oldest
        FROM analytics.dead_letters
        GROUP BY topic
        """);

    public static IReadOnlyList<ViewDefinition> All { get; } = [DailyOrders, CatalogChurn, DeadLetterBacklog];
}

public static class ViewCatalog
{
    public static ViewDefinition? Find(string name) => Views.All.FirstOrDefault(v => v.Name == name);

    public static string CreateStatement(ViewDefinition view) =>
        $"CREATE OR REPLACE VIEW {view.Name} OPTIONS(description=\"{view.Description}\") AS\n{view.Sql}";
}
