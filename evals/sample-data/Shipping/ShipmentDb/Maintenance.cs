namespace Shop.Shipping.ShipmentDb;

public record RetentionRule(string Table, string Column, TimeSpan KeepFor);

/// <summary>How long rows live. Shipments themselves are kept for accounting; scans and audit rows are not.</summary>
public static class ShipmentRetention
{
    public static IReadOnlyList<RetentionRule> Rules { get; } = new[]
    {
        new RetentionRule("shipment_scans", "scanned_at", TimeSpan.FromDays(180)),
        new RetentionRule("shipment_audit", "changed_at", TimeSpan.FromDays(365)),
        new RetentionRule("carrier_bookings", "booked_at", TimeSpan.FromDays(730)),
    };

    public static string DeleteSql(RetentionRule rule, DateTimeOffset now) =>
        $"delete from {rule.Table} where {rule.Column} < '{now - rule.KeepFor:u}';";

    public static IEnumerable<string> Script(DateTimeOffset now) => Rules.Select(r => DeleteSql(r, now));
}

public static class ShipmentRoles
{
    public const string TrackingReader = "tracking_reader";
    public const string ShipmentApi = "shipment_api";
    public const string CarrierGateway = "carrier_gateway";

    public static IReadOnlyList<string> All { get; } = new[] { TrackingReader, ShipmentApi, CarrierGateway };

    public static string GrantsFor(string role) => role switch
    {
        TrackingReader => "grant select on shipments, shipment_scans to tracking_reader; grant update (polled_at, last_scan, status) on shipments to tracking_reader;",
        ShipmentApi => "grant select, insert, update on shipments to shipment_api; grant insert on shipment_audit to shipment_api;",
        CarrierGateway => "grant select, insert, update on carrier_bookings to carrier_gateway;",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown database role")
    };
}
