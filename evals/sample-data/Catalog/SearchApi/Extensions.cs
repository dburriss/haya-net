namespace Shop.Catalog.SearchApi;

public static class SearchExtensions
{
    public static bool IsEmpty(this SearchResult result) => result.Total == 0;

    public static int PageCount(this SearchResult result) =>
        (int)Math.Min(ResultWindow.LastPage, (result.Total + ResultWindow.PageSize - 1) / ResultWindow.PageSize);

    public static IEnumerable<SearchHit> Strong(this IEnumerable<SearchHit> hits, double minimum) => hits.Where(h => h.Score >= minimum);

    public static string Quoted(this string text) => $"\"{text.Replace("\"", "\\\"")}\"";
}
