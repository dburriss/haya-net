namespace Shop.Billing.FraudCheck;

public static class FraudFlags
{
    public const string CacheScores = "cache-scores";
    public const string VelocityRule = "velocity-rule";
    public const string StoreDecisions = "store-decisions";
}

public class FraudFeatureSet(IReadOnlyDictionary<string, bool> flags)
{
    public bool IsOn(string flag) => flags.TryGetValue(flag, out var on) && on;
}
