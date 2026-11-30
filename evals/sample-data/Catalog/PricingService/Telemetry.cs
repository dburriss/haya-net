namespace Shop.Catalog.PricingService;

public static class PricingMetrics
{
    public const string BasketCalls = "pricing.basket.calls";
    public const string SkusPriced = "pricing.skus.priced";
    public const string SkusUnpriced = "pricing.skus.unpriced";
    public const string RulesReloads = "pricing.rules.reloads";
}

public class PricingCounters
{
    private readonly Dictionary<string, long> _values = new();

    public void Add(string name, long by = 1) => _values[name] = _values.GetValueOrDefault(name) + by;

    public long Value(string name) => _values.GetValueOrDefault(name);

    public double UnpricedRatio()
    {
        var priced = Value(PricingMetrics.SkusPriced);
        var unpriced = Value(PricingMetrics.SkusUnpriced);
        return priced + unpriced == 0 ? 0 : (double)unpriced / (priced + unpriced);
    }
}
