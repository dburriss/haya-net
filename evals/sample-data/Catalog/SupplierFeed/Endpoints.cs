namespace Shop.Catalog.SupplierFeed;

public record UploadRoute(string Verb, string Template, Func<byte[], Task<int>> Handle);

public static class SupplierFeedEndpoints
{
    public static IReadOnlyList<UploadRoute> Map(SupplierFeed feed) => new[]
    {
        new UploadRoute("PUT", "/inbox", async body =>
        {
            await feed.Receive(body);
            return body.Length;
        })
    };
}
