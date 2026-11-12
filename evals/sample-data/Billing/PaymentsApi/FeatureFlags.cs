namespace Shop.Billing.PaymentsApi;

public static class FeatureNames
{
    public const string StoreAttempts = "store-attempts";
    public const string StrictCurrency = "strict-currency";
    public const string ShadowVisaCheck = "shadow-visa-check";
}

public class PaymentFeatures(IReadOnlyDictionary<string, bool> flags)
{
    private static readonly IReadOnlyDictionary<string, bool> Defaults = new Dictionary<string, bool>
    {
        [FeatureNames.StoreAttempts] = true,
        [FeatureNames.StrictCurrency] = false,
        [FeatureNames.ShadowVisaCheck] = false
    };

    public bool IsOn(string name) => flags.TryGetValue(name, out var on) ? on : Defaults.GetValueOrDefault(name);
}
