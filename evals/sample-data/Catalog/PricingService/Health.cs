namespace Shop.Catalog.PricingService;

public record ProbeResult(string Name, bool Ok, string Detail);

public class RuleFreshnessProbe(TimeProvider clock, TimeSpan tolerance)
{
    public ProbeResult Check(DateTimeOffset loadedAt)
    {
        var age = clock.GetUtcNow() - loadedAt;
        return age <= tolerance
            ? new ProbeResult("rules", true, $"loaded {age.TotalSeconds:0}s ago")
            : new ProbeResult("rules", false, $"rules are {age.TotalMinutes:0} minutes old");
    }
}
