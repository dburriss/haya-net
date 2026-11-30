namespace Shop.Catalog.PricingService;

/// <summary>The price calculation before promotions existed: one flat price per sku, in cents.</summary>
public static class FlatPrices
{
    [Obsolete("Use PriceCalculator. Kept for the 2019 partner export, which still asks for flat prices.")]
    public static decimal? For(string sku, IReadOnlyList<PriceRuleDto> rules, DateTimeOffset at) =>
        rules.Where(r => r.Sku == sku && r.Kind == RuleKind.Base && r.IsActive(at)).Select(r => (decimal?)(r.Value / 100m)).FirstOrDefault();

    public static string Format(decimal price) => price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
