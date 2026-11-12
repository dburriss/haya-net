namespace Shop.Billing.PaymentGateway;

/// <summary>Response-code tables of the previous acquirer, kept so old settlement files can still be read.</summary>
public static class LegacyAcquirerCodes
{
    private static readonly Dictionary<string, string> Table = new()
    {
        ["000"] = "00",
        ["116"] = "51",
        ["909"] = "96"
    };

    [Obsolete("The old acquirer was switched off; use DeclineClassifier for current codes.")]
    public static string ToNetworkCode(string legacy) => Table.GetValueOrDefault(legacy, "05");

    public static bool IsLegacyFormat(string code) => code.Length == 3 && code.All(char.IsDigit);
}
