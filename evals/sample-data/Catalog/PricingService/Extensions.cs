namespace Shop.Catalog.PricingService;

public static class PricingExtensions
{
    public static decimal InEuros(this long cents) => cents / 100m;

    public static bool IsPromotion(this PriceRuleDto rule) => rule.Kind == RuleKind.Promotion;

    public static IEnumerable<PriceRuleDto> ActiveAt(this IEnumerable<PriceRuleDto> rules, DateTimeOffset at) =>
        rules.Where(r => r.IsActive(at));

    public static IReadOnlyDictionary<string, IReadOnlyList<PriceRuleDto>> BySku(this IEnumerable<PriceRuleDto> rules) =>
        rules.GroupBy(r => r.Sku).ToDictionary(g => g.Key, g => (IReadOnlyList<PriceRuleDto>)g.ToList());
}
