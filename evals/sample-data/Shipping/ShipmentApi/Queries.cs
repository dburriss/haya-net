namespace Shop.Shipping.ShipmentApi;

public static class ShipmentQueries
{
    public const string Insert = """
        insert into shipments (id, order_id, status, carrier, tracking_number, weight_grams)
        values (@id, @order_id, @status, @carrier, @tracking_number, @weight_grams)
        """;

    public const string ByOrder = """
        select id, status, carrier, tracking_number, weight_grams
        from shipments
        where order_id = @order_id
        """;

    public const string SetStatus = """
        update shipments set status = @status where id = @id
        """;
}
