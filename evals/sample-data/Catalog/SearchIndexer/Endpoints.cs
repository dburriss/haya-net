namespace Shop.Catalog.SearchIndexer;

public record AdminRoute(string Verb, string Template, Func<string?, Task<object?>> Handle);

/// <summary>Internal HTTP surface: the search API queries the index through it, and operators can nudge the consumer.</summary>
public static class IndexerEndpoints
{
    public static IReadOnlyList<AdminRoute> Map(SearchIndexer indexer) => new[]
    {
        new AdminRoute("POST", "/admin/poll", async _ => await indexer.RunOnce()),
        new AdminRoute("POST", "/admin/apply", async body =>
        {
            var change = ChangeReader.Read("manual", body);
            await indexer.Handle(change);
            return change.Sku;
        })
    };
}
