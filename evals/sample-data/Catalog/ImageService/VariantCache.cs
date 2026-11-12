namespace Shop.Catalog.ImageService;

/// <summary>In-process cache of recently served variants so a popular product does not hit the bucket on every request.</summary>
public class VariantCache(VariantCacheOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, (DateTimeOffset Expires, byte[] Bytes)> _entries = new();
    private readonly LinkedList<string> _order = new();

    public byte[]? Get(string key)
    {
        if (!_entries.TryGetValue(key, out var entry)) return null;
        if (entry.Expires > clock.GetUtcNow()) return entry.Bytes;

        Remove(key);
        return null;
    }

    public void Put(string key, byte[] bytes)
    {
        if (_entries.ContainsKey(key)) Remove(key);
        while (_entries.Count >= options.MaxEntries && _order.Last is not null) Remove(_order.Last.Value);

        _entries[key] = (clock.GetUtcNow() + options.Ttl, bytes);
        _order.AddFirst(key);
    }

    private void Remove(string key)
    {
        _entries.Remove(key);
        _order.Remove(key);
    }
}
