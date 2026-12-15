using Haya;

[assembly: App(
    Name = "PricingRules",
    Description = "Holds the pricing rules",
    System = "Catalog",
    Repository = "shop/pricingrules",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "pricing", "rules-engine" })]

namespace Shop.Catalog.PricingRules;

[Responsibility(Description = "Stores and serves pricing rules", Tags = new[] { "discounts", "rules-engine" })]
public class PricingRules
{
    // Tomorrow's prices are handed out a day early so the pricing service has them cached when they start.
    private static readonly TimeSpan LookAhead = TimeSpan.FromHours(24);

    private readonly List<Rule> _rules = new();

    public Task<IReadOnlyList<Rule>> Rules()
    {
        var now = DateTimeOffset.UtcNow;
        IReadOnlyList<Rule> current = _rules
            .Where(r => r.ValidUntil > now && r.ValidFrom <= now + LookAhead)
            .OrderBy(r => r.Sku)
            .ThenBy(r => r.ValidFrom)
            .ToList();
        return Task.FromResult(current);
    }

    public void Add(Rule rule)
    {
        var problem = RuleChecks.Problem(rule);
        if (problem is not null) throw new ArgumentException(problem);

        var clash = _rules.FirstOrDefault(r => RuleChecks.Collides(r, rule));
        if (clash is not null)
            throw new InvalidOperationException($"{rule.Sku} already has a {clash.Kind} rule from {clash.ValidFrom:u} to {clash.ValidUntil:u}");

        _rules.Add(rule);
    }
}
