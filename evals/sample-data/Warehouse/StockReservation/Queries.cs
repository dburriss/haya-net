namespace Shop.Warehouse.StockReservation;

public static class StockQueries
{
    // Stock free for this order: on hand minus other orders' holds.
    public const string Available = """
        select i.sku, i.on_hand - i.reserved + coalesce(r.quantity, 0)
        from stock_items i
        left join stock_reservations r on r.sku = i.sku and r.order_id = @order_id
        where i.sku = any(@skus)
        """;

    public const string Hold = """
        with held as (
          insert into stock_reservations (order_id, sku, quantity, expires_at)
          values (@order_id, @sku, @quantity, @expires_at)
          returning sku
        )
        update stock_items set reserved = reserved + @quantity
        where sku in (select sku from held)
        """;

    public const string ReleaseOrder = """
        with gone as (
          delete from stock_reservations where order_id = @order_id returning sku, quantity
        )
        update stock_items i set reserved = i.reserved - g.quantity
        from gone g where i.sku = g.sku
        """;

    public const string ReleaseExpired = """
        with gone as (
          delete from stock_reservations where expires_at < @now returning sku, quantity
        )
        update stock_items i set reserved = i.reserved - g.quantity
        from gone g where i.sku = g.sku
        """;
}
