namespace Shop.Catalog.SearchApi;

public record SearchRoute(string Verb, string Template, Func<IReadOnlyDictionary<string, string>, Task<object?>> Handle);

public static class SearchEndpoints
{
    public static IReadOnlyList<SearchRoute> Map(SearchApi api) => new[]
    {
        new SearchRoute("GET", "/search", async args =>
        {
            var page = args.TryGetValue("page", out var p) && int.TryParse(p, out var n) ? n : 1;
            return await api.Search(QuerySanitizer.Clean(args.GetValueOrDefault("q")), page);
        })
    };
}
