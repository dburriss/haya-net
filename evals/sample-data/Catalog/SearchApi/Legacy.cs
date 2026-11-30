namespace Shop.Catalog.SearchApi;

/// <summary>Query syntax of the old search box: "category:tv samsung". Bookmarked searches still use it.</summary>
public static class OldQuerySyntax
{
    [Obsolete("The search box no longer produces this syntax; remove once the bookmark traffic is gone.")]
    public static (string? Category, string Words) Split(string raw)
    {
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var category = parts.FirstOrDefault(p => p.StartsWith("category:", StringComparison.OrdinalIgnoreCase));
        var words = string.Join(' ', parts.Where(p => p != category));
        return (category?[9..], words);
    }
}
