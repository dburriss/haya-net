namespace Shop.Billing.RefundService;

/// <summary>Customer-facing wording per reason code, and which ones count against the seller in monthly stats.</summary>
public static class ReasonCatalog
{
    private static readonly Dictionary<string, (string Label, bool CountsAgainstSeller)> Entries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["requested_by_customer"] = ("Customer changed their mind", false),
        ["faulty"] = ("Item was faulty", true),
        ["duplicate"] = ("Charged twice", true),
        ["fraudulent"] = ("Card used without permission", false)
    };

    public static string LabelFor(string reason) => Entries.TryGetValue(reason, out var e) ? e.Label : reason;

    public static bool CountsAgainstSeller(string reason) => Entries.TryGetValue(reason, out var e) && e.CountsAgainstSeller;
}
