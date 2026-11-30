namespace Shop.Storefront.ContentCms;

/// <summary>Least-recently-used cache of rendered landing pages.</summary>
public class PageCache(int capacity)
{
    private readonly Dictionary<string, LinkedListNode<(string Key, LandingPage Page)>> _index = new();
    private readonly LinkedList<(string Key, LandingPage Page)> _usage = new();

    public static string KeyOf(string slug, string locale) => $"{locale}:{slug}";

    public LandingPage? Get(string slug, string locale)
    {
        if (!_index.TryGetValue(KeyOf(slug, locale), out var node)) return null;
        _usage.Remove(node);
        _usage.AddFirst(node);
        return node.Value.Page;
    }

    public void Set(string slug, string locale, LandingPage page)
    {
        var key = KeyOf(slug, locale);
        if (_index.Remove(key, out var existing)) _usage.Remove(existing);
        _index[key] = _usage.AddFirst((key, page));
        while (_index.Count > capacity)
        {
            var last = _usage.Last!;
            _usage.RemoveLast();
            _index.Remove(last.Value.Key);
        }
    }
}

public class LocaleFallback(ContentCmsOptions options)
{
    public IReadOnlyList<string> Chain(string requested)
    {
        var chain = new List<string> { requested };
        var language = requested.Split('-')[0];
        chain.AddRange(options.Locales.Where(l => l != requested && l.StartsWith(language, StringComparison.OrdinalIgnoreCase)));
        if (!chain.Contains(options.FallbackLocale)) chain.Add(options.FallbackLocale);
        return chain;
    }
}
