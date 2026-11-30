namespace Shop.Catalog.CatalogApi;

public record Route(string Verb, string Template, Func<IReadOnlyDictionary<string, string>, Task<object?>> Handle);

/// <summary>The HTTP surface of the catalog. Handlers only translate; the work is in <see cref="CatalogApi"/>.</summary>
public static class CatalogEndpoints
{
    public static IReadOnlyList<Route> Map(CatalogApi api) => new[]
    {
        new Route("GET", "/products/{id}", async args => await api.GetProduct(args["id"])),
        new Route("GET", "/categories/{category}", async args =>
        {
            int? size = args.TryGetValue("size", out var s) && int.TryParse(s, out var n) ? n : null;
            var page = args.TryGetValue("page", out var p) && int.TryParse(p, out var m) ? m : 1;
            return await api.ListCategory(args["category"], page, size);
        })
    };
}
