namespace Shop.Catalog.PricingRules;

public interface IRuleEvent
{
    string Sku { get; }
    DateTimeOffset At { get; }
}

public record RuleAdded(string Sku, RuleKind Kind, DateTimeOffset At) : IRuleEvent;

public record RuleRejected(string Sku, string Reason, DateTimeOffset At) : IRuleEvent;

public record RulesSwept(int Removed, DateTimeOffset Before, DateTimeOffset At) : IRuleEvent
{
    public string Sku => "*";
}

public class RuleEventLog
{
    private readonly List<IRuleEvent> _events = new();

    public void Append(IRuleEvent e) => _events.Add(e);

    public IReadOnlyList<IRuleEvent> ForSku(string sku) => _events.Where(e => e.Sku == sku).ToList();
}
