namespace Shop.Catalog.SearchIndexer;

public static class IndexerExtensions
{
    public static bool IsTombstone(this ProductChanged change) => ChangeReader.IsRemoval(change);

    public static string Truncate(this string text, int max) => text.Length <= max ? text : text[..max];

    public static IEnumerable<ProductChanged> Updates(this IEnumerable<ProductChanged> changes) =>
        changes.Where(c => !c.IsTombstone());

    public static IEnumerable<string> RemovedSkus(this IEnumerable<ProductChanged> changes) =>
        changes.Where(c => c.IsTombstone()).Select(c => c.Sku);
}
