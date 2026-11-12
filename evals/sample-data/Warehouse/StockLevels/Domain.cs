namespace Shop.Warehouse.StockLevels;

public enum StockStatus
{
    OutOfStock,
    Low,
    InStock
}

public static class StockLevelPolicy
{
    public const int LowStockThreshold = 5;
    public const int MaxSkusPerRequest = 100;

    public static StockStatus StatusFor(int available) =>
        available <= 0 ? StockStatus.OutOfStock
        : available < LowStockThreshold ? StockStatus.Low
        : StockStatus.InStock;
}

public class StockLevelCache
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, (DateTimeOffset At, int Available)> _entries = new();

    public bool TryGet(string sku, DateTimeOffset now, out int available)
    {
        if (_entries.TryGetValue(sku, out var entry) && now - entry.At < MaxAge)
        {
            available = entry.Available;
            return true;
        }

        available = 0;
        return false;
    }

    public void Put(string sku, int available, DateTimeOffset now) =>
        _entries[sku] = (now, available);
}
