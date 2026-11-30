namespace Shop.Catalog.PricingRules;

/// <summary>Business limits that go beyond the shape checks in <see cref="RuleChecks"/>.</summary>
public class PromotionPolicy(RuleLimitsOptions limits)
{
    public string? Problem(Rule rule)
    {
        if (rule.Kind != RuleKind.Promotion) return null;
        return rule.ValidUntil - rule.ValidFrom > limits.LongestPromotion
            ? $"A promotion can run for at most {limits.LongestPromotion.TotalDays:0} days"
            : null;
    }
}

public record RuleDiff(IReadOnlyList<Rule> Added, IReadOnlyList<Rule> Removed);

public static class RuleDiffs
{
    public static RuleDiff Between(IReadOnlyList<Rule> before, IReadOnlyList<Rule> after) =>
        new(after.Except(before).ToList(), before.Except(after).ToList());
}
