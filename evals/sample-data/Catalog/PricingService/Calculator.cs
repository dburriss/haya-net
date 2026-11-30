namespace Shop.Catalog.PricingService;

public class DiscountPolicy
{
    // However generous a promotion is, it never takes more than this many percent off the base price.
    public int Ceiling { get; init; } = 40;

    public long Percent(long requested) => Math.Clamp(requested, 0, Ceiling);
}

public class PriceCalculator(DiscountPolicy policy)
{
    public Price? Calculate(string sku, IReadOnlyList<PriceRuleDto> rules, DateTimeOffset at)
    {
        var active = rules.Where(r => r.Sku == sku && r.IsActive(at)).ToList();
        var basePrice = active.Where(r => r.Kind == RuleKind.Base).OrderByDescending(r => r.ValidFrom).FirstOrDefault();
        if (basePrice is null) return null;

        var off = active.Where(r => r.Kind == RuleKind.Promotion).Sum(r => r.Value);
        var percent = policy.Percent(off);
        var cents = (long)Math.Round(basePrice.Value * (100 - percent) / 100m, MidpointRounding.AwayFromZero);
        return new Price(sku, cents / 100m, percent > 0);
    }
}
