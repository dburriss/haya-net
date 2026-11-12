namespace Shop.Storefront.MobileBff;

/// <summary>Settings bound from the <c>MobileBff</c> section of appsettings.</summary>
public class MobileBffOptions
{
    public const string SectionName = "MobileBff";

    public string MinimumAppVersion { get; set; } = "4.2.0";
    public int ProductPageSize { get; set; } = 50;
    public int OfflineQueueLimit { get; set; } = 20;
    public RateLimitOptions RateLimit { get; set; } = new();
    public UpstreamTimeouts Timeouts { get; set; } = new();
    public Dictionary<string, bool> Flags { get; set; } = new();
}

public class RateLimitOptions
{
    public int RequestsPerMinute { get; set; } = 60;
    public int Burst { get; set; } = 10;
}

public class UpstreamTimeouts
{
    public int CatalogSeconds { get; set; } = 8;
    public int CheckoutSeconds { get; set; } = 20;
    public int AuthSeconds { get; set; } = 5;
    public int TrackingSeconds { get; set; } = 6;
}

public static class MobileFlags
{
    public const string BiometricLogin = "biometric_login";
    public const string ParcelMap = "parcel_map";
    public const string CompactProductList = "compact_product_list";

    public static bool IsOn(MobileBffOptions options, string flag) =>
        options.Flags.TryGetValue(flag, out var on) ? on : flag == CompactProductList;
}
