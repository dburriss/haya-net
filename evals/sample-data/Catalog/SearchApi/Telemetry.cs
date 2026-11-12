namespace Shop.Catalog.SearchApi;

public static class SearchMetrics
{
    public const string Queries = "search.queries";
    public const string Empty = "search.empty";
    public const string TypoRetries = "search.typo-retries";
    public const string CacheHits = "search.cache-hits";
}

public class SearchCounters
{
    private readonly Dictionary<string, long> _values = new();

    public void Count(string metric) => _values[metric] = _values.GetValueOrDefault(metric) + 1;

    public long Of(string metric) => _values.GetValueOrDefault(metric);

    public double EmptyRate() => Of(SearchMetrics.Queries) == 0 ? 0 : Of(SearchMetrics.Empty) / (double)Of(SearchMetrics.Queries);
}
