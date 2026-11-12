namespace Shop.Catalog.SearchIndexer;

public static class IndexerMetrics
{
    public const string Indexed = "indexer.indexed";
    public const string Removed = "indexer.removed";
    public const string Parked = "indexer.parked";
    public const string Lag = "indexer.lag-seconds";
}

public class IndexerCounters
{
    private readonly Dictionary<string, long> _values = new();

    public void Add(string name, long by = 1) => _values[name] = _values.GetValueOrDefault(name) + by;

    public void Set(string name, long value) => _values[name] = value;

    public long Get(string name) => _values.GetValueOrDefault(name);
}
