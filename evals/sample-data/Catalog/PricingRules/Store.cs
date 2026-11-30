namespace Shop.Catalog.PricingRules;

public interface IRuleStore
{
    Task<IReadOnlyList<Rule>> LoadAll();
    Task Save(Rule rule);
    Task<int> DeleteEndedBefore(DateTimeOffset cutoff);
}

public static class RuleSql
{
    public const string SelectAll =
        "SELECT sku, kind, value, valid_from, valid_until FROM price_rules ORDER BY sku, valid_from";

    public const string Insert =
        "INSERT INTO price_rules (sku, kind, value, valid_from, valid_until) VALUES (@sku, @kind, @value, @from, @until)";

    public const string DeleteEnded =
        "DELETE FROM price_rules WHERE valid_until < @cutoff";

    public const string CountBySku =
        "SELECT sku, COUNT(*) FROM price_rules WHERE valid_until > now() GROUP BY sku HAVING COUNT(*) > 3";
}

public class InMemoryRuleStore : IRuleStore
{
    private readonly List<Rule> _rules = new();

    public Task<IReadOnlyList<Rule>> LoadAll() => Task.FromResult<IReadOnlyList<Rule>>(_rules.ToList());

    public Task Save(Rule rule)
    {
        _rules.Add(rule);
        return Task.CompletedTask;
    }

    public Task<int> DeleteEndedBefore(DateTimeOffset cutoff) =>
        Task.FromResult(_rules.RemoveAll(r => r.ValidUntil < cutoff));
}

public record RuleRow(string Sku, string Kind, long Value, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil);

public static class RuleRows
{
    public static RuleRow ToRow(Rule rule) => new(rule.Sku, rule.Kind.ToString().ToLowerInvariant(), rule.Value, rule.ValidFrom, rule.ValidUntil);

    public static Rule FromRow(RuleRow row) =>
        new(row.Sku, Enum.Parse<RuleKind>(row.Kind, ignoreCase: true), row.Value, row.ValidFrom, row.ValidUntil);
}
