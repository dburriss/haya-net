namespace Shop.Catalog.CatalogApi;

public static class CacheKeys
{
    public static string Product(string id) => $"catalog:product:{id}";
    public static string Category(string category, int page, int size, string sort) => $"catalog:category:{category}:{page}:{size}:{sort}";
    public static string Facets(string category) => $"catalog:facets:{category}";
}

public class ProductCache(ProductCacheOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, (DateTimeOffset Expires, object Value)> _entries = new();
    private readonly object _gate = new();

    public bool IsEnabled => options.Enabled;

    public bool TryGet<T>(string key, out T? value)
    {
        value = default;
        if (!options.Enabled) return false;

        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry)) return false;
            if (entry.Expires <= clock.GetUtcNow())
            {
                _entries.Remove(key);
                return false;
            }
            value = (T)entry.Value;
            return true;
        }
    }

    public void Set<T>(string key, T value) where T : notnull
    {
        if (!options.Enabled) return;

        lock (_gate)
        {
            if (_entries.Count >= options.MaxEntries) EvictOldest();
            _entries[key] = (clock.GetUtcNow() + options.Ttl, value);
        }
    }

    public void Invalidate(string prefix)
    {
        lock (_gate)
        {
            foreach (var key in _entries.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
                _entries.Remove(key);
        }
    }

    private void EvictOldest()
    {
        var oldest = _entries.OrderBy(e => e.Value.Expires).First().Key;
        _entries.Remove(oldest);
    }
}
