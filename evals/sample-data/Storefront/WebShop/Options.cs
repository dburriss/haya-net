namespace Shop.Storefront.WebShop;

/// <summary>Settings bound from the <c>WebShop</c> section of appsettings.</summary>
public class WebShopOptions
{
    public const string SectionName = "WebShop";

    public string SiteName { get; set; } = "Shop";
    public string DefaultCurrency { get; set; } = "EUR";
    public string DefaultLocale { get; set; } = "nl-NL";
    public int RecentlyViewedCapacity { get; set; } = 12;
    public UpstreamOptions Catalog { get; set; } = new() { BaseAddress = "http://catalog-api.internal/", TimeoutSeconds = 10 };
    public UpstreamOptions Search { get; set; } = new() { BaseAddress = "http://search-api.internal/", TimeoutSeconds = 3 };
    public UpstreamOptions Basket { get; set; } = new() { BaseAddress = "http://basket-api.internal/", TimeoutSeconds = 5 };
    public UpstreamOptions Checkout { get; set; } = new() { BaseAddress = "http://checkout-api.internal/", TimeoutSeconds = 15 };
    public RetryOptions Retry { get; set; } = new();
    public EventBufferOptions Events { get; set; } = new();
}

public class UpstreamOptions
{
    public string BaseAddress { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 10;

    public TimeSpan Timeout => TimeSpan.FromSeconds(TimeoutSeconds);
}

public class RetryOptions
{
    public int MaxAttempts { get; set; } = 3;
    public int InitialDelayMs { get; set; } = 200;
    public int MaxDelayMs { get; set; } = 2000;
}

public class EventBufferOptions
{
    public int BatchSize { get; set; } = 20;
    public int FlushIntervalSeconds { get; set; } = 15;
}

/// <summary>Named toggles. A flag that is not mentioned in configuration keeps the default given here.</summary>
public static class FlagNames
{
    public const string WishlistButton = "wishlist-button";
    public const string ExpressCheckout = "express-checkout";
    public const string NewProductGrid = "new-product-grid";
    public const string StickyBasket = "sticky-basket";
}

public interface IFlagSource
{
    bool? TryGet(string flag);
}

public class ConfiguredFlags(IReadOnlyDictionary<string, bool> values) : IFlagSource
{
    public bool? TryGet(string flag) => values.TryGetValue(flag, out var on) ? on : null;
}

public class FeatureGate(IFlagSource source)
{
    private static readonly IReadOnlyDictionary<string, bool> Defaults = new Dictionary<string, bool>
    {
        [FlagNames.WishlistButton] = true,
        [FlagNames.ExpressCheckout] = false,
        [FlagNames.NewProductGrid] = false,
        [FlagNames.StickyBasket] = true
    };

    public bool IsOn(string flag) => source.TryGet(flag) ?? (Defaults.TryGetValue(flag, out var fallback) && fallback);
}
