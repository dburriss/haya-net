namespace Shop.Catalog.PricingRules;

public static class RuleMetrics
{
    public const string Added = "rules.added";
    public const string Rejected = "rules.rejected";
    public const string Served = "rules.served";
    public const string SweptTotal = "rules.swept";
}

public class RuleCounters
{
    private readonly Dictionary<string, long> _counts = new();

    public void Bump(string metric, long by = 1) => _counts[metric] = _counts.GetValueOrDefault(metric) + by;

    public long Get(string metric) => _counts.GetValueOrDefault(metric);
}
