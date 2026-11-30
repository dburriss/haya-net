using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Warehouse.StockLevels;

public static class StockLevelsTelemetry
{
    public const string SourceName = "Shop.Warehouse.StockLevels";

    public static readonly ActivitySource Activities = new(SourceName);
    public static readonly Meter Meter = new(SourceName, "1.0");

    public static readonly Counter<long> SkusRequested = Meter.CreateCounter<long>("stock_levels.skus_requested");
    public static readonly Counter<long> CacheMisses = Meter.CreateCounter<long>("stock_levels.cache_misses");
    public static readonly Histogram<double> ReadSeconds = Meter.CreateHistogram<double>("stock_levels.read_seconds");

    public static Activity? StartRead(int skuCount)
    {
        var activity = Activities.StartActivity("stock-levels.read");
        activity?.SetTag("sku.count", skuCount);
        return activity;
    }

    public static void Record(int requested, int missed, TimeSpan elapsed)
    {
        SkusRequested.Add(requested);
        CacheMisses.Add(missed);
        ReadSeconds.Record(elapsed.TotalSeconds);
    }
}
