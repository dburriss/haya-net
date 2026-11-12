namespace Shop.Catalog.ReviewsApi;

public static class ReviewMetrics
{
    public const string Submitted = "reviews.submitted";
    public const string Held = "reviews.held";
    public const string Replaced = "reviews.replaced";
    public const string Throttled = "reviews.throttled";
}

public class ReviewCounters
{
    private readonly Dictionary<string, long> _values = new();

    public void Add(string name, long by = 1) => _values[name] = _values.GetValueOrDefault(name) + by;

    public long Get(string name) => _values.GetValueOrDefault(name);

    public double HeldShare() => Get(ReviewMetrics.Submitted) == 0 ? 0 : Get(ReviewMetrics.Held) / (double)Get(ReviewMetrics.Submitted);
}
