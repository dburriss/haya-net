namespace Shop.Catalog.CatalogApi;

public static class FlagNames
{
    public const string RelatedProducts = "catalog.related-products";
    public const string FacetCounts = "catalog.facet-counts";
    public const string StrictSlugs = "catalog.strict-slugs";
}

/// <summary>Flags are read from configuration; anything not configured takes the default below.</summary>
public class CatalogFlags(IReadOnlyDictionary<string, bool> configured)
{
    private static readonly Dictionary<string, bool> Defaults = new()
    {
        [FlagNames.RelatedProducts] = false,
        [FlagNames.FacetCounts] = true,
        [FlagNames.StrictSlugs] = false
    };

    public bool IsOn(string flag) =>
        configured.TryGetValue(flag, out var on) ? on : Defaults.GetValueOrDefault(flag);
}
