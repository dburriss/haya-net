namespace Shop.Catalog.CatalogApi;

public static class SortKeys
{
    public const string Newest = "newest";
    public const string PriceAscending = "price-asc";
    public const string PriceDescending = "price-desc";
    public const string Name = "name";
    public const string Popular = "popular";
}

public record SortSpec(string Key, string Field, bool Descending)
{
    private static readonly Dictionary<string, SortSpec> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        [SortKeys.Newest] = new(SortKeys.Newest, "createdAt", true),
        [SortKeys.PriceAscending] = new(SortKeys.PriceAscending, "priceCents", false),
        [SortKeys.PriceDescending] = new(SortKeys.PriceDescending, "priceCents", true),
        [SortKeys.Name] = new(SortKeys.Name, "name", false),
        [SortKeys.Popular] = new(SortKeys.Popular, "salesRank", false)
    };

    /// <summary>A sort the shop does not know is not an error: a stale bookmark should still show a page.</summary>
    public static SortSpec Resolve(string? requested, string fallback) =>
        requested is not null && Known.TryGetValue(requested, out var found)
            ? found
            : Known[fallback];

    public string ToMongo() => $"{{ \"{Field}\": {(Descending ? -1 : 1)} }}";
}

public record FacetValue(string Value, int Count);

public record Facet(string Name, IReadOnlyList<FacetValue> Values);

public class FacetBuilder(BrowseOptions options)
{
    public Facet Build(string name, IEnumerable<string> observed)
    {
        var values = observed
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .GroupBy(v => v.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new FacetValue(g.Key, g.Count()))
            .OrderByDescending(v => v.Count)
            .ThenBy(v => v.Value, StringComparer.OrdinalIgnoreCase)
            .Take(options.FacetValueLimit)
            .ToList();
        return new Facet(name, values);
    }
}
