namespace Shop.Warehouse.StockLevels;

public static class StockLevelsExtensions
{
    public static IEnumerable<IReadOnlyList<T>> InBatches<T>(this IReadOnlyList<T> source, int size)
    {
        for (var i = 0; i < source.Count; i += size)
            yield return source.Skip(i).Take(size).ToList();
    }

    /// <summary>Upper-cases and strips the separators scanners sometimes add.</summary>
    public static string ToCanonicalSku(this string sku) =>
        sku.Trim().ToUpperInvariant().Replace(" ", "").Replace("_", "-");

    public static bool IsSellableSku(this string sku) =>
        !sku.StartsWith(SkuConventions.SamplePrefix, StringComparison.OrdinalIgnoreCase);

    public static Dictionary<TKey, TValue> ToDictionaryLast<TSource, TKey, TValue>(
        this IEnumerable<TSource> source, Func<TSource, TKey> key, Func<TSource, TValue> value) where TKey : notnull
    {
        var result = new Dictionary<TKey, TValue>();
        foreach (var item in source) result[key(item)] = value(item);
        return result;
    }
}

public static class SkuConventions
{
    // Warehouse sample and test stock is labelled with this prefix and never shown in availability reports.
    public const string SamplePrefix = "SMP-";
    public const int MinLength = 4;
    public const int MaxLength = 24;

    public static bool LooksValid(string sku) => sku.Length is >= MinLength and <= MaxLength;
}
