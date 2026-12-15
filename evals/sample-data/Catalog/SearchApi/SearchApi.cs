using System.Net.Http.Json;
using Haya;

[assembly: App(
    Name = "SearchApi",
    Description = "Product search",
    System = "Catalog",
    Repository = "shop/searchapi",
    Owner = "Catalog team",
    Technology = "Elasticsearch",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "search", "customer-facing" })]

namespace Shop.Catalog.SearchApi;

[Responsibility(Description = "Answers product searches")]
public class SearchApi(SearchIndexerClient searchIndexer)
{
    private readonly QueryNormalizer _normalizer = new();

    public async Task<SearchResult> Search(string query, int page)
    {
        var normalized = _normalizer.Normalize(query);
        if (normalized.Length < QueryShape.ShortestUseful) return SearchResult.None(query, page);

        if (page < 1 || page > ResultWindow.LastPage)
            throw new ArgumentOutOfRangeException(nameof(page), $"Only the first {ResultWindow.Depth} hits can be paged through");

        var response = await Ask(normalized, page, QueryShape.Exact);

        // A query that finds nothing is retried once, tolerating typos, before the customer is told there is nothing.
        if (response.Total == 0) response = await Ask(normalized, page, QueryShape.Typo);

        return new SearchResult(
            query,
            page,
            ResultWindow.PageSize,
            response.Total,
            response.Hits.Select(h => new SearchHit(h.Sku, h.Name, h.Score)).ToList());
    }

    private Task<SearchIndexerResponse> Ask(string normalized, int page, int fuzziness) =>
        searchIndexer.QueryIndex(new SearchIndexerRequest
        {
            Query = normalized,
            From = (page - 1) * ResultWindow.PageSize,
            Size = ResultWindow.PageSize,
            Fuzziness = fuzziness
        });
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "HTTPS",
    DataDescription = "Query index",
    Description = "Keeps the search index up to date",
    Name = "SearchIndexer",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/searchindexer",
    Owner = "Catalog team")]
public class SearchIndexerClient(HttpClient http)
{
    public async Task<SearchIndexerResponse> QueryIndex(SearchIndexerRequest request)
    {
        using var reply = await http.PostAsJsonAsync("/index/query", request);
        reply.EnsureSuccessStatusCode();
        return await reply.Content.ReadFromJsonAsync<SearchIndexerResponse>() ?? new SearchIndexerResponse();
    }
}
