namespace Shop.Billing.LedgerService;

public static class LedgerFlags
{
    public const string PublishEvents = "publish-posted-events";
    public const string EnforcePeriods = "enforce-closed-periods";
    public const string ReplayShortcut = "replay-shortcut";
}

public class LedgerFeatureSet(IReadOnlyDictionary<string, bool> flags)
{
    public bool IsOn(string flag) => flags.TryGetValue(flag, out var on) && on;
}
