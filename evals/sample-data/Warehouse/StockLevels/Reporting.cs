namespace Shop.Warehouse.StockLevels;

/// <summary>Builds the compact sellable view used by internal dashboards, separate from the catalog reply.</summary>
public class SellableReport(IStockItemRepository items, StockLevelsOptions options, TimeProvider clock)
{
    public async Task<IReadOnlyList<StockLevelView>> For(IReadOnlyList<string> skus, CancellationToken ct = default)
    {
        var wanted = skus.Select(s => s.ToCanonicalSku()).Where(s => s.IsSellableSku()).Distinct().ToList();
        if (wanted.Count > options.MaxRequestSkus)
            throw new ArgumentException($"At most {options.MaxRequestSkus} skus");

        var started = clock.GetTimestamp();
        using var activity = StockLevelsTelemetry.StartRead(wanted.Count);
        var rows = await items.Read(wanted, ct);

        var now = clock.GetUtcNow();
        var views = rows
            .Where(r => options.Features.IncludeDiscontinued || !r.Discontinued)
            .Select(r => StockItemMapper.ToSnapshot(r, now))
            .Select(StockItemMapper.ToLine)
            .Select(StockItemMapper.ToView)
            .ToList();

        StockLevelsTelemetry.Record(wanted.Count, wanted.Count, clock.GetElapsedTime(started));
        return views;
    }
}

public static class StockLevelLabels
{
    public static string Describe(StockLevelSummary summary) =>
        $"{summary.Total} products, {summary.Low} low, {summary.OutOfStock} out of stock";
}
