namespace Shop.Catalog.PricingRules;

public static class RuleExtensions
{
    public static bool IsPromotion(this Rule rule) => rule.Kind == RuleKind.Promotion;

    public static bool IsActiveAt(this Rule rule, DateTimeOffset at) => rule.ValidFrom <= at && at < rule.ValidUntil;

    public static TimeSpan Length(this Rule rule) => rule.ValidUntil - rule.ValidFrom;

    public static IEnumerable<Rule> ForSku(this IEnumerable<Rule> rules, string sku) => rules.Where(r => r.Sku == sku);

    public static IReadOnlyList<Rule> StartingBetween(this IEnumerable<Rule> rules, DateTimeOffset from, DateTimeOffset until) =>
        rules.Where(r => r.ValidFrom >= from && r.ValidFrom < until).OrderBy(r => r.ValidFrom).ToList();
}
