namespace Shop.Storefront.WebShop;

/// <summary>Reads the flat key/value pairs that the host flattens appsettings into, e.g. <c>WebShop:Retry:MaxAttempts</c>.</summary>
public static class OptionsReader
{
    public static WebShopOptions Read(IReadOnlyDictionary<string, string> flat)
    {
        var options = new WebShopOptions();
        Apply(flat, "WebShop:SiteName", v => options.SiteName = v);
        Apply(flat, "WebShop:DefaultCurrency", v => options.DefaultCurrency = v);
        Apply(flat, "WebShop:RecentlyViewedCapacity", v => options.RecentlyViewedCapacity = int.Parse(v));
        Apply(flat, "WebShop:Catalog:TimeoutSeconds", v => options.Catalog.TimeoutSeconds = int.Parse(v));
        Apply(flat, "WebShop:Search:TimeoutSeconds", v => options.Search.TimeoutSeconds = int.Parse(v));
        Apply(flat, "WebShop:Retry:MaxAttempts", v => options.Retry.MaxAttempts = int.Parse(v));
        Apply(flat, "WebShop:Events:BatchSize", v => options.Events.BatchSize = int.Parse(v));
        return options;
    }

    private static void Apply(IReadOnlyDictionary<string, string> flat, string key, Action<string> set)
    {
        if (flat.TryGetValue(key, out var value) && value.Length > 0) set(value);
    }
}

public static class Locales
{
    public static readonly IReadOnlyList<string> Supported = new[] { "nl-NL", "nl-BE", "en-GB", "de-DE" };

    public static string Resolve(string? requested, string fallback) =>
        requested is not null && Supported.Contains(requested, StringComparer.OrdinalIgnoreCase) ? requested : fallback;
}

/// <summary>Limits that look like the paging limits but belong to the CSV export used by customer service.</summary>
public static class ExportLimits
{
    public const int MaxPageSize = 500;
    public const int MaxRows = 10_000;
}
