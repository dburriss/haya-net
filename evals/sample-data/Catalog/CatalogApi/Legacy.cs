namespace Shop.Catalog.CatalogApi;

/// <summary>Resolves the product URLs of the shop before the 2021 relaunch ("/p/12345-some-name"). Old links still arrive from newsletters.</summary>
public static class LegacyUrls
{
    [Obsolete("Redirect old links at the edge instead; kept until the newsletter archive is retired.")]
    public static string? ProductIdFrom(string path)
    {
        if (!path.StartsWith("/p/", StringComparison.Ordinal)) return null;
        var rest = path[3..];
        var dash = rest.IndexOf('-');
        return dash < 0 ? rest : rest[..dash];
    }

    public static string ToCurrent(string legacyCategory) =>
        legacyCategory.Replace('_', '-').ToLowerInvariant();
}
