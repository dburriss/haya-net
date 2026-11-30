using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Ordering.BasketApi;

public enum HealthState
{
    Healthy,
    Degraded,
    Unhealthy
}

public record HealthReport(string Name, HealthState State, string? Detail);

public interface IHealthProbe
{
    string Name { get; }
    Task<HealthReport> Check(CancellationToken ct);
}

/// <summary>Reports degraded when too many recent price lookups timed out.</summary>
public class PricingHealthProbe(PricingOutcomeWindow window) : IHealthProbe
{
    public string Name => "pricing";

    public Task<HealthReport> Check(CancellationToken ct)
    {
        var ratio = window.TimeoutRatio();
        var state = ratio switch
        {
            > 0.5 => HealthState.Unhealthy,
            > 0.2 => HealthState.Degraded,
            _ => HealthState.Healthy
        };
        return Task.FromResult(new HealthReport(Name, state, $"{ratio:P0} of the last {window.Capacity} lookups timed out"));
    }
}

/// <summary>Ring buffer of the latest pricing outcomes.</summary>
public class PricingOutcomeWindow(int capacity = 50)
{
    private readonly Queue<bool> _timedOut = new();
    private readonly object _gate = new();

    public int Capacity => capacity;

    public void Record(bool didTimeOut)
    {
        lock (_gate)
        {
            _timedOut.Enqueue(didTimeOut);
            while (_timedOut.Count > capacity) _timedOut.Dequeue();
        }
    }

    public double TimeoutRatio()
    {
        lock (_gate) return _timedOut.Count == 0 ? 0 : (double)_timedOut.Count(t => t) / _timedOut.Count;
    }
}

public static class BasketTelemetry
{
    public const string SourceName = "Shop.Ordering.Basket";
    public static readonly ActivitySource Source = new(SourceName);
    private static readonly Meter Meter = new(SourceName);

    public static readonly Counter<long> LinesAdded = Meter.CreateCounter<long>("basket.lines_added");
    public static readonly Counter<long> RulesRejected = Meter.CreateCounter<long>("basket.rule_rejections");
    public static readonly Histogram<double> PricingMs = Meter.CreateHistogram<double>("basket.pricing_ms");

    public static Activity? StartAdd(string basketId) =>
        Source.StartActivity("basket.add_line")?.SetTag("basket.id", basketId);
}

public class BasketException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
}

public class BasketLockedException(string basketId) : BasketException($"Basket {basketId} is being checked out", "basket_locked");

public class UnknownSkuException(string sku) : BasketException($"Unknown product {sku}", "unknown_sku");

/// <summary>Small helper that retries an async call a fixed number of times with a constant pause.</summary>
public static class Retry
{
    public static async Task<T> Run<T>(Func<Task<T>> action, int retries, TimeSpan delay)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return await action(); }
            catch (Exception e) when (attempt < retries && e is not ArgumentException)
            {
                await Task.Delay(delay);
            }
        }
    }
}

/// <summary>Remembers recent unit prices for a short time so a burst of adds does not call pricing each time.</summary>
public class RecentPriceMemo(PriceFreshnessPolicy freshness, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (decimal Price, DateTimeOffset At)> _entries = new();

    public bool TryGet(string sku, out decimal price)
    {
        price = 0;
        if (!_entries.TryGetValue(sku, out var hit) || freshness.NeedsRefresh(hit.At, clock())) return false;
        price = hit.Price;
        return true;
    }

    public void Remember(string sku, decimal price) => _entries[sku] = (price, clock());

    public int Evict() =>
        _entries.Where(e => freshness.NeedsRefresh(e.Value.At, clock())).Select(e => e.Key).ToList().Count(_entries.Remove);
}

/// <summary>Picks baskets that were left with items for a reminder message.</summary>
public class AbandonedBasketScanner(TimeSpan quietFor)
{
    public IEnumerable<string> Pick(IEnumerable<Basket> baskets, DateTimeOffset now) =>
        baskets.Where(b => !b.IsEmpty() && now - b.UpdatedAt >= quietFor).Select(b => b.Id);
}

public static class BasketEvents
{
    public record LineAdded(string BasketId, string Sku, int Quantity, DateTimeOffset At);
    public record LineRemoved(string BasketId, string Sku, DateTimeOffset At);
    public record BasketMerged(string FromBasketId, string IntoBasketId, int LinesMoved, DateTimeOffset At);
}

/// <summary>Merges the basket a guest built into the basket of the account they just logged in to.</summary>
public class GuestBasketMerger(FeatureFlags flags, BasketRules rules)
{
    public BasketEvents.BasketMerged? Merge(Basket guest, Basket account)
    {
        if (!flags.MergeGuestBasket || guest.IsEmpty()) return null;
        var moved = 0;
        foreach (var line in guest.Lines)
        {
            var existing = account.Lines.FirstOrDefault(l => l.Sku == line.Sku);
            var quantity = (existing?.Quantity ?? 0) + line.Quantity;
            if (!rules.CanAdd(account, line.Sku, line.Quantity).IsValid) continue;
            account.Put(line with { Quantity = quantity });
            moved++;
        }
        return new BasketEvents.BasketMerged(guest.Id, account.Id, moved, DateTimeOffset.UtcNow);
    }
}

public static class LegacyBasketCodec
{
    /// <summary>Pipe separated format written by the first PHP storefront; still read for baskets older than the migration.</summary>
    [Obsolete("Use BasketMapper.FromJson. Kept to read baskets stored before the JSON format.")]
    public static Basket? FromPipeFormat(string id, string text)
    {
        var parts = text.Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        var basket = new Basket(id, "EUR");
        foreach (var part in parts)
        {
            var bits = part.Split(':');
            if (bits.Length != 3) continue;
            basket.Put(new BasketLine(bits[0], int.Parse(bits[1]), new Money(decimal.Parse(bits[2], System.Globalization.CultureInfo.InvariantCulture), "EUR")));
        }
        return basket;
    }
}
