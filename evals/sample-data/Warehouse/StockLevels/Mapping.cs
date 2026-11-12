namespace Shop.Warehouse.StockLevels;

/// <summary>Per-SKU figure kept by the warm-up job. Not the same thing as the reply line.</summary>
public record StockLevelSnapshot(string Sku, int Free, DateTimeOffset TakenAt);

public record StockLevelSummary(int Total, int Low, int OutOfStock);

public record StockLevelView(string Sku, string Label, int Free);

public static class StockItemMapper
{
    public static StockLevelSnapshot ToSnapshot(StockItemRow row, DateTimeOffset now) =>
        new(row.Sku, Math.Max(row.Free, 0), now);

    public static StockLevelLine ToLine(StockLevelSnapshot snapshot) =>
        new(snapshot.Sku, snapshot.Free, StockLevelPolicy.StatusFor(snapshot.Free));

    public static StockLevelView ToView(StockLevelLine line) =>
        new(line.Sku, line.Status switch
        {
            StockStatus.OutOfStock => "Out of stock",
            StockStatus.Low => "Only a few left",
            _ => "In stock"
        }, line.Available);

    public static StockLevelSummary Summarise(IEnumerable<StockLevelLine> lines)
    {
        var all = lines.ToList();
        return new StockLevelSummary(
            all.Count,
            all.Count(l => l.Status == StockStatus.Low),
            all.Count(l => l.Status == StockStatus.OutOfStock));
    }
}
