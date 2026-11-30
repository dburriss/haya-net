namespace Shop.Catalog.SearchApi;

public class ResultCache(ResultCacheOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, (DateTimeOffset Expires, SearchResult Result)> _entries = new();

    /// <summary>Only the first page is worth keeping: that is where nearly all of the traffic is.</summary>
    public bool Eligible(int page) => options.Enabled && page == 1;

    public SearchResult? Find(string normalized, int page)
    {
        if (!Eligible(page)) return null;
        if (!_entries.TryGetValue(normalized, out var entry)) return null;
        if (entry.Expires > clock.GetUtcNow()) return entry.Result;

        _entries.Remove(normalized);
        return null;
    }

    public void Remember(string normalized, SearchResult result)
    {
        if (!Eligible(result.Page)) return;
        if (_entries.Count >= options.MaxQueries) _entries.Remove(_entries.First().Key);
        _entries[normalized] = (clock.GetUtcNow() + options.Ttl, result);
    }
}
