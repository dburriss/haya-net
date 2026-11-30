namespace Shop.Catalog.CatalogApi;

public static class CatalogExtensions
{
    public static IEnumerable<T[]> InChunks<T>(this IEnumerable<T> source, int size)
    {
        var bucket = new List<T>(size);
        foreach (var item in source)
        {
            bucket.Add(item);
            if (bucket.Count < size) continue;
            yield return bucket.ToArray();
            bucket.Clear();
        }
        if (bucket.Count > 0) yield return bucket.ToArray();
    }

    public static string Slugify(this string title) =>
        string.Join('-', title.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public static bool IsSellable(this ProductView view) =>
        view.Price is not null && view.Availability is not Availability.OutOfStock;

    public static IReadOnlyList<ProductView> Sellable(this IEnumerable<ProductView> views) =>
        views.Where(v => v.IsSellable()).ToList();
}
