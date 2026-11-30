namespace Shop.Billing.FraudModel;

/// <summary>An input the model scores with. A feature retired in version N is no longer scored from version N onward.</summary>
public record FeatureEntry(string Name, int IntroducedIn, int? RetiredIn = null)
{
    public bool IsUsedIn(int schemaVersion) =>
        schemaVersion >= IntroducedIn && (RetiredIn is null || schemaVersion < RetiredIn);
}

public static class FeatureCatalogue
{
    public static readonly FeatureEntry[] Entries =
    [
        new("amount_log", 1),
        new("night", 1),
        new("round_amount", 1),
        new("country_mismatch", 1, RetiredIn: 4),
        new("card_age_days", 1, RetiredIn: 3),
        new("card_age_bucket", 3),
        new("velocity_1h", 2),
        new("velocity_24h", 2, RetiredIn: 5),
        new("velocity_10m", 4),
        new("device_fp_age", 2, RetiredIn: 3),
        new("device_fp_stability", 3),
        new("email_domain_risk", 1),
        new("email_domain_class", 3, RetiredIn: 4),
        new("shipping_billing_distance", 2),
        new("ip_geo_distance", 3),
        new("ip_geo_distance_km", 1, RetiredIn: 3),
        new("basket_size", 4),
        new("basket_value_ratio", 2),
        new("first_order", 1, RetiredIn: 6),
        new("account_age_days", 2),
    ];

    public static IReadOnlyList<FeatureEntry> For(int schemaVersion) =>
        Entries.Where(e => e.IsUsedIn(schemaVersion)).ToList();

    public static int CountFor(int schemaVersion) => For(schemaVersion).Count;
}
