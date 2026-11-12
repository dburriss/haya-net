using System.Collections.Concurrent;

namespace Shop.Storefront.WebShop;

/// <summary>Per-shopper list of the last products opened, newest first.</summary>
public class RecentlyViewedList(int capacity)
{
    private readonly LinkedList<string> _skus = new();

    public IReadOnlyList<string> Skus => _skus.ToList();

    public void Add(string sku)
    {
        _skus.Remove(sku);
        _skus.AddFirst(sku);
        while (_skus.Count > capacity) _skus.RemoveLast();
    }
}

public class CategoryMenuCache
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<MenuEntry> Entries)> _menus = new();

    public IReadOnlyList<MenuEntry>? Find(string locale, DateTimeOffset now) =>
        _menus.TryGetValue(locale, out var hit) && now - hit.At < Lifetime ? hit.Entries : null;

    public void Store(string locale, IReadOnlyList<MenuEntry> entries, DateTimeOffset now) => _menus[locale] = (now, entries);

    public void Invalidate() => _menus.Clear();
}

public record MenuEntry(string Key, string Label, IReadOnlyList<MenuEntry> Children);

public class SearchSuggestionCache(int maxEntries)
{
    private readonly Dictionary<string, IReadOnlyList<string>> _entries = new();
    private readonly Queue<string> _order = new();

    public bool TryGet(string prefix, out IReadOnlyList<string> suggestions) => _entries.TryGetValue(prefix, out suggestions!);

    public void Put(string prefix, IReadOnlyList<string> suggestions)
    {
        if (_entries.TryAdd(prefix, suggestions)) _order.Enqueue(prefix);
        while (_entries.Count > maxEntries && _order.TryDequeue(out var oldest)) _entries.Remove(oldest);
    }
}
