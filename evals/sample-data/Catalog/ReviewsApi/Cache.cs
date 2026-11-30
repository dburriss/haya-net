namespace Shop.Catalog.ReviewsApi;

public class SummaryCache(ReviewsCacheOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, (DateTimeOffset Expires, RatingSummary Summary)> _entries = new();

    public RatingSummary? Find(string sku) =>
        _entries.TryGetValue(sku, out var e) && e.Expires > clock.GetUtcNow() ? e.Summary : null;

    public void Keep(string sku, RatingSummary summary)
    {
        if (_entries.Count >= options.MaxProducts) _entries.Clear();
        _entries[sku] = (clock.GetUtcNow() + options.SummaryTtl, summary);
    }

    public void Forget(string sku) => _entries.Remove(sku);
}
