namespace Shop.Warehouse.StockLevels;

public class StockLevelsRequest
{
    public List<string> Skus { get; init; } = new();
}

public class StockLevelsReply
{
    public List<StockLevelLine> Lines { get; init; } = new();
    public DateTimeOffset AsOf { get; init; }
}

public record StockLevelLine(string Sku, int Available, StockStatus Status);
