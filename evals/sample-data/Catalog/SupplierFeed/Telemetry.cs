namespace Shop.Catalog.SupplierFeed;

public static class FeedMetrics
{
    public const string Received = "supplierfeed.received";
    public const string Duplicates = "supplierfeed.duplicates";
    public const string Refused = "supplierfeed.refused";
    public const string Bytes = "supplierfeed.bytes";
}

public class FeedCounters
{
    private readonly Dictionary<string, long> _values = new();

    public void Add(string name, long by = 1) => _values[name] = _values.GetValueOrDefault(name) + by;

    public long Get(string name) => _values.GetValueOrDefault(name);
}
