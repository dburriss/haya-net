namespace Shop.Catalog.CatalogApi;

/// <summary>Filter and pipeline documents as the shell would show them. Kept in one place so they can be pasted into mongosh.</summary>
public static class ProductFilters
{
    public const string ByCategory = "{ \"category\": \"{0}\", \"discontinuedAt\": null }";
    public const string BySku = "{ \"sku\": \"{0}\" }";
    public const string CategoryCounts = "[ { \"$match\": { \"discontinuedAt\": null } }, { \"$group\": { \"_id\": \"$category\", \"n\": { \"$sum\": 1 } } } ]";

    public static string ForCategories(IEnumerable<string> categories)
    {
        var quoted = string.Join(", ", categories.Select(c => $"\"{c}\""));
        return $"{{ \"category\": {{ \"$in\": [{quoted}] }}, \"discontinuedAt\": null }}";
    }
}

public class RelatedProducts(RelatedProductsOptions options)
{
    public IReadOnlyList<Product> Pick(Product anchor, IEnumerable<Product> candidates)
    {
        return candidates
            .Where(c => c.Id != anchor.Id && c.Category == anchor.Category)
            .Select(c => (Product: c, Shared: SharedWords(anchor, c)))
            .Where(x => x.Shared >= options.MinSharedAttributes)
            .OrderByDescending(x => x.Shared)
            .Take(options.Count)
            .Select(x => x.Product)
            .ToList();
    }

    private static int SharedWords(Product a, Product b) =>
        a.Name.Split(' ').Intersect(b.Name.Split(' '), StringComparer.OrdinalIgnoreCase).Count();
}
