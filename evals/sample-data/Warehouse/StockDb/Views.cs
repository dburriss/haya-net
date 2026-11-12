namespace Shop.Warehouse.StockDb;

/// <summary>Read-side views that the reporting tools query instead of the base tables.</summary>
public record ViewDefinition(string Name, string Sql, string Purpose);

public static class StockViews
{
    public static IReadOnlyList<ViewDefinition> All { get; } = new[]
    {
        new ViewDefinition("v_stock_free", """
            create or replace view v_stock_free as
            select sku, on_hand - reserved as free, updated_at
            from stock_items;
            """, "Sellable units per product"),
        new ViewDefinition("v_open_reservations", """
            create or replace view v_open_reservations as
            select order_id, count(*) as lines, sum(quantity) as units, max(expires_at) as latest_expiry
            from stock_reservations
            where expires_at >= now()
            group by order_id;
            """, "One row per order that still holds stock"),
        new ViewDefinition("v_stale_reservations", """
            create or replace view v_stale_reservations as
            select order_id, sku, quantity, expires_at
            from stock_reservations
            where expires_at < now() - interval '10 minutes';
            """, "Holds the sweeper should already have released"),
    };

    public static ViewDefinition Named(string name) =>
        All.FirstOrDefault(v => v.Name == name) ?? throw new KeyNotFoundException($"No view {name}");

    public static string Script() => string.Join(Environment.NewLine, All.Select(v => v.Sql));
}
