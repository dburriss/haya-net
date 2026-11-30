namespace Shop.Catalog.ReviewsApi;

public record ReviewRoute(string Verb, string Template, Func<IReadOnlyDictionary<string, string>, Task<object?>> Handle);

public static class ReviewsEndpoints
{
    public static IReadOnlyList<ReviewRoute> Map(ReviewsApi api) => new[]
    {
        new ReviewRoute("GET", "/products/{sku}/reviews", async args => await api.ListReviews(args["sku"])),
        new ReviewRoute("GET", "/products/{sku}/rating", async args => await api.Summary(args["sku"]))
    };
}
