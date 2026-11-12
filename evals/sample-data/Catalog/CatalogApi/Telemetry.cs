using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Shop.Catalog.CatalogApi;

public static class MetricNames
{
    public const string ProductReads = "catalog.product.reads";
    public const string ListingUnpriced = "catalog.listing.unpriced";
    public const string CacheHits = "catalog.cache.hits";
    public const string CacheMisses = "catalog.cache.misses";
}

public class CounterSet
{
    private readonly Dictionary<string, long> _values = new();

    public void Increment(string name, long by = 1) =>
        _values[name] = _values.GetValueOrDefault(name) + by;

    public long Read(string name) => _values.GetValueOrDefault(name);

    public IReadOnlyDictionary<string, long> Snapshot() => new Dictionary<string, long>(_values);
}

public sealed class OperationTimer(ILogger<OperationTimer> log, string operation) : IDisposable
{
    private readonly Stopwatch _watch = Stopwatch.StartNew();

    public void Dispose()
    {
        _watch.Stop();
        if (_watch.ElapsedMilliseconds > 250)
            log.LogWarning("{Operation} took {Elapsed} ms", operation, _watch.ElapsedMilliseconds);
    }
}
