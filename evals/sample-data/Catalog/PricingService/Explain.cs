namespace Shop.Catalog.PricingService;

public record PriceStep(string Label, decimal Amount);

/// <summary>Shows how a price came about. Only used by support tooling, never in a basket call.</summary>
public class PriceExplainer
{
    public IReadOnlyList<PriceStep> Explain(string sku, IReadOnlyList<PriceRuleDto> rules, DateTimeOffset at)
    {
        var active = rules.Where(r => r.Sku == sku && r.IsActive(at)).ToList();
        var steps = new List<PriceStep>();

        var basePrice = active.Where(r => r.Kind == RuleKind.Base).OrderByDescending(r => r.ValidFrom).FirstOrDefault();
        if (basePrice is null) return steps;

        steps.Add(new PriceStep("base", basePrice.Value / 100m));
        foreach (var promotion in active.Where(r => r.Kind == RuleKind.Promotion))
            steps.Add(new PriceStep($"promotion {promotion.Value}%", -(basePrice.Value * promotion.Value / 10000m)));
        return steps;
    }
}
