namespace Shop.Billing.RefundService;

/// <summary>Reason strings the old returns portal sent before the codes were standardised.</summary>
public static class LegacyReasons
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["changed mind"] = "requested_by_customer",
        ["broken"] = "faulty",
        ["double charge"] = "duplicate"
    };

    [Obsolete("The returns portal sends codes now.")]
    public static string Upgrade(string legacyReason) => Map.GetValueOrDefault(legacyReason, legacyReason);

    public static bool IsLegacy(string reason) => Map.ContainsKey(reason);
}
