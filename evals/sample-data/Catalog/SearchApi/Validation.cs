namespace Shop.Catalog.SearchApi;

public static class QuerySanitizer
{
    private static readonly char[] Reserved = { '+', '-', '=', '&', '|', '!', '(', ')', '{', '}', '[', ']', '^', '"', '~', '*', '?', ':', '\\', '/' };

    public static string Clean(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var chars = raw.Select(c => Array.IndexOf(Reserved, c) >= 0 || char.IsControl(c) ? ' ' : c);
        return string.Join(' ', new string(chars.ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}

public class PagingRequestChecks
{
    public string? Problem(int page, int? size) =>
        page < 1 ? "Pages start at 1"
        : size is not null && size != ResultWindow.PageSize ? $"Page size is fixed at {ResultWindow.PageSize}"
        : null;
}
