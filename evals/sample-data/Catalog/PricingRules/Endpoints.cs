namespace Shop.Catalog.PricingRules;

public record RuleRoute(string Verb, string Template, Func<string?, Task<object?>> Handle);

public static class PricingRulesEndpoints
{
    public static IReadOnlyList<RuleRoute> Map(PricingRules rules) => new[]
    {
        new RuleRoute("GET", "/rules", async _ => await rules.Rules()),
        new RuleRoute("PUT", "/rules", body =>
        {
            var batch = new BatchLoader(new RuleLimitsOptions());
            batch.Parse(body ?? "", out var parsed);
            foreach (var rule in parsed) rules.Add(rule);
            return Task.FromResult<object?>(parsed.Count);
        })
    };
}
