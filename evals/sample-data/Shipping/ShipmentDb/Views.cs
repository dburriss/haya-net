namespace Shop.Shipping.ShipmentDb;

public record ViewDefinition(string Name, string Sql, string Purpose);

public static class ShipmentViews
{
    public static IReadOnlyList<ViewDefinition> All { get; } = new[]
    {
        new ViewDefinition("v_shipments_by_status", """
            create or replace view v_shipments_by_status as
            select status, count(*) as total, min(created_at) as oldest
            from shipments group by status;
            """, "Dispatch board counters"),
        new ViewDefinition("v_unpolled_shipments", """
            create or replace view v_unpolled_shipments as
            select id, order_id, tracking_number
            from shipments
            where polled_at is null and status in ('Booked', 'Ready', 'Collected');
            """, "Parcels the tracking service has not asked the carrier about yet"),
        new ViewDefinition("v_daily_volume", """
            create or replace view v_daily_volume as
            select date_trunc('day', created_at) as day, carrier, count(*) as parcels, sum(weight_grams) / 1000.0 as kg
            from shipments group by 1, 2;
            """, "Parcels and weight per carrier per day"),
    };

    public static ViewDefinition Named(string name) =>
        All.FirstOrDefault(v => v.Name == name) ?? throw new KeyNotFoundException($"No view {name}");
}
