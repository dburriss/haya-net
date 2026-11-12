namespace Shop.Storefront.WebShop;

/// <summary>Formats prices the way the previous storefront did, with a comma and a trailing euro sign.</summary>
[Obsolete("Use Money.Format; kept for the order e-mail templates that are still being moved")]
public static class LegacyPriceFormatter
{
    public static string Euro(long cents) => $"{cents / 100},{cents % 100:00} €";
}

public static class LegacyUrls
{
    public static string ProductPath(string sku) => $"/p/{sku.ToLowerInvariant()}";

    public static string CategoryPath(string category) => $"/c/{category.ToUrlSlug()}";
}
