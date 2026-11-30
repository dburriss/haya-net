namespace Shop.Billing.RefundService;

public static class RefundFlags
{
    public const string PartialRefunds = "partial-refunds";
    public const string EnforceWindow = "enforce-refund-window";
    public const string NotifyOnApproval = "notify-on-approval";
}

public class RefundFeatureSet(IReadOnlyDictionary<string, bool> flags)
{
    public bool IsOn(string flag) => flags.TryGetValue(flag, out var on) && on;
}
