namespace Shop.Ordering.BasketApi;

public enum PromoKind
{
    PercentOff,
    AmountOff,
    FreeCheapest
}

public record Promotion(string Code, PromoKind Kind, decimal Value, DateTimeOffset ValidUntil, string? SkuFamily);

public class PromotionCatalogue(IEnumerable<Promotion> promotions)
{
    private readonly Dictionary<string, Promotion> _byCode = promotions.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

    public Promotion? Find(PromoCode code) => _byCode.GetValueOrDefault(code.Value);

    public IEnumerable<Promotion> Active(DateTimeOffset now) => _byCode.Values.Where(p => p.ValidUntil > now);
}

public record PromoOutcome(bool Applied, Money Discount, string? Reason);

public class PromotionEngine(PromotionCatalogue catalogue, DiscountPolicy policy)
{
    public PromoOutcome Evaluate(Basket basket, string rawCode, DateTimeOffset now)
    {
        if (!PromoCode.TryParse(rawCode, out var code)) return new PromoOutcome(false, Money.Zero(basket.Currency), "The code is malformed");
        var promo = catalogue.Find(code);
        if (promo is null) return new PromoOutcome(false, Money.Zero(basket.Currency), "Unknown code");
        if (promo.ValidUntil <= now) return new PromoOutcome(false, Money.Zero(basket.Currency), "The code has expired");

        var eligible = basket.Lines.Where(l => promo.SkuFamily is null || l.Sku.StartsWith(promo.SkuFamily, StringComparison.OrdinalIgnoreCase)).ToList();
        if (eligible.Count == 0) return new PromoOutcome(false, Money.Zero(basket.Currency), "Nothing in the basket qualifies");

        var subtotal = MoneyParsing.Sum(eligible.Select(l => l.LineTotal), basket.Currency);
        var discount = promo.Kind switch
        {
            PromoKind.PercentOff => MoneyParsing.Percent(subtotal, policy.Clamp((int)promo.Value)),
            PromoKind.AmountOff => new Money(Math.Min(promo.Value, subtotal.Amount), basket.Currency),
            _ => eligible.OrderBy(l => l.UnitPrice.Amount).First().UnitPrice
        };
        return new PromoOutcome(true, discount, null);
    }
}

public class BundleSuggester(FeatureFlags flags)
{
    private static readonly Dictionary<string, string[]> Pairs = new()
    {
        ["CAM"] = ["SDCARD", "BAG"],
        ["LAP"] = ["MOUSE", "SLEEVE"],
        ["PHN"] = ["CASE", "CABLE"]
    };

    public IEnumerable<string> Suggest(Basket basket)
    {
        if (!flags.BundleSuggestions) yield break;
        var have = basket.Lines.Select(l => l.Sku).ToHashSet();
        foreach (var line in basket.Lines)
        {
            var family = line.Sku.Split('-')[0];
            if (!Pairs.TryGetValue(family, out var partners)) continue;
            foreach (var partner in partners.Where(p => !have.Contains(p))) yield return partner;
        }
    }
}

public static class BasketStats
{
    public static decimal AverageUnitPrice(Basket basket) =>
        basket.Lines.Count == 0 ? 0 : basket.Lines.Sum(l => l.UnitPrice.Amount * l.Quantity) / Math.Max(1, basket.UnitCount());

    public static IReadOnlyDictionary<string, int> UnitsByFamily(Basket basket) =>
        basket.Lines.GroupBy(l => l.Sku.Split('-')[0]).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
}
