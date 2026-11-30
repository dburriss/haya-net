namespace Shop.Warehouse.StockLevels;

/// <summary>Keeps the most requested SKUs warm so the first catalog request of the day is not slow.</summary>
public class HotSkuWarmupJob(IStockItemRepository items, IStockEventSink events, StockLevelsOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, StockLevelSnapshot> _last = new();
    private int _failures;

    public int ConsecutiveFailures => _failures;

    public async Task RunAsync(CancellationToken ct)
    {
        var interval = TimeSpan.FromSeconds(options.Refresh.IntervalSeconds);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Tick(ct);
                _failures = 0;
            }
            catch (StockSourceUnavailableException)
            {
                _failures++;
                if (_failures >= options.Refresh.MaxConsecutiveFailures) throw;
            }

            await Task.Delay(interval, ct);
        }
    }

    public async Task Tick(CancellationToken ct)
    {
        if (!options.Features.WarmHotSkus) return;

        var now = clock.GetUtcNow();
        var hot = await items.HotSkus(options.Refresh.HotSkuCount, now.AddHours(-24), ct);
        var rows = await items.Read(hot, ct);

        foreach (var row in rows)
        {
            var snapshot = StockItemMapper.ToSnapshot(row, now);
            if (options.Features.EmitLowStockEvents && _last.TryGetValue(row.Sku, out var before))
            {
                foreach (var stockEvent in StockEventFactory.Between(before, snapshot))
                    events.Publish(stockEvent);
            }

            _last[row.Sku] = snapshot;
        }
    }
}

public static class RetryPolicy
{
    /// <summary>Linear wait with a ceiling, used by the warm-up job when the database is restarting.</summary>
    public static TimeSpan DelayFor(int failures, TimeSpan step, TimeSpan ceiling)
    {
        var wait = step * Math.Max(failures, 1);
        return wait > ceiling ? ceiling : wait;
    }
}
