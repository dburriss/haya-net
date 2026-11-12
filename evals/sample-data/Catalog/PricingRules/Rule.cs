namespace Shop.Catalog.PricingRules;

public enum RuleKind
{
    Base,
    Promotion
}

public record Rule(string Sku, RuleKind Kind, long Value, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil);

public static class RuleChecks
{
    public static string? Problem(Rule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Sku)) return "A sku is required";
        if (rule.ValidUntil <= rule.ValidFrom) return "A rule must end after it starts";
        if (rule.Kind == RuleKind.Base && rule.Value <= 0) return "A base price must be positive";
        if (rule.Kind == RuleKind.Promotion && rule.Value is <= 0 or > 100) return "A promotion is between 1 and 100 percent";
        return null;
    }

    // Two rules of the same kind for one sku may not run at the same time. A base price and a promotion may.
    public static bool Collides(Rule existing, Rule candidate) =>
        existing.Sku == candidate.Sku
        && existing.Kind == candidate.Kind
        && existing.ValidFrom < candidate.ValidUntil
        && candidate.ValidFrom < existing.ValidUntil;
}
