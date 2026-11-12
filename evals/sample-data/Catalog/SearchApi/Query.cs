namespace Shop.Catalog.SearchApi;

public static class QueryShape
{
    public const int Terms = 8;
    public const int ShortestUseful = 2;
    public const int Exact = 0;
    public const int Typo = 2;
}

public static class ResultWindow
{
    public const int PageSize = 20;
    public const int Depth = 1000;
    public const int LastPage = Depth / PageSize;
}

public class QueryNormalizer
{
    public string Normalize(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return "";

        var words = query
            .ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(QueryShape.Terms);
        return string.Join(' ', words);
    }
}
