namespace Shop.Warehouse.StockDb;

/// <summary>Fixture rows loaded into local and test databases. Never run against production.</summary>
public static class StockSeed
{
    public static IReadOnlyList<(string Sku, int OnHand)> Items { get; } = new[]
    {
        ("TST-0001", 120),
        ("TST-0002", 4),
        ("TST-0003", 0),
        ("CANARY-0001", 10),
    };

    public static IEnumerable<string> Statements() =>
        Items.Select(i => $"insert into stock_items (sku, on_hand) values ('{i.Sku}', {i.OnHand}) on conflict (sku) do nothing;");

    [Obsolete("The nightly export table was dropped; read v_stock_free instead.")]
    public const string LegacyExportTable = "stock_export_nightly";
}
