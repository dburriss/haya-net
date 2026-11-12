namespace Shop.Warehouse.StockLevels;

public static class StockLevelQueries
{
    public const string Available = """
        select sku, on_hand - reserved
        from stock_items
        where sku = any(@skus)
        """;
}
