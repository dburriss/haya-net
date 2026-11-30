namespace Shop.Billing.PaymentGateway;

public static class GatewayFlags
{
    public const string VisaFirstForDebit = "visa-first-for-debit";
    public const string StoreCharges = "store-charges";
    public const string VerboseProviderLogs = "verbose-provider-logs";
}

public class GatewayFeatureSet(IReadOnlyDictionary<string, bool> flags)
{
    public bool IsEnabled(string name) => flags.TryGetValue(name, out var on) && on;

    public IEnumerable<string> Enabled => flags.Where(f => f.Value).Select(f => f.Key).OrderBy(n => n);
}
