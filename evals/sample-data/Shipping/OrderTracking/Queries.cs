namespace Shop.Shipping.OrderTracking;

public static class TrackingQueries
{
    public const string ByOrder = """
        select id, order_id, status, tracking_number, polled_at, last_scan
        from shipments
        where order_id = @order_id
        """;

    public const string SaveScan = """
        update shipments
        set status = @status, last_scan = @last_scan, polled_at = @polled_at
        where id = @id
        """;
}
