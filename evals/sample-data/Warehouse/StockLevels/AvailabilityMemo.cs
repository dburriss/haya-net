namespace Shop.Warehouse.StockLevels;

/// <summary>Short-lived memo of the last availability query.</summary>
public static class AvailabilityMemo
{
    public static readonly TimeSpan Ttl = TimeSpan.FromSeconds(45);

    public static bool IsFresh(DateTimeOffset stored, DateTimeOffset now) => now - stored < Ttl;
}
