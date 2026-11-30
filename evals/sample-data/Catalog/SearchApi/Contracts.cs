namespace Shop.Catalog.SearchApi;

/// <summary>Answer to GET /search?q=&amp;page=. Hits are ordered by score, best first.</summary>
public record SearchResult(string Query, int Page, int PageSize, long Total, IReadOnlyList<SearchHit> Hits)
{
    public static SearchResult None(string query, int page) =>
        new(query, page, ResultWindow.PageSize, 0, Array.Empty<SearchHit>());
}

public record SearchHit(string Sku, string Name, double Score);

public class SearchIndexerRequest
{
    public string Query { get; init; } = "";
    public int From { get; init; }
    public int Size { get; init; } = ResultWindow.PageSize;
    public int Fuzziness { get; init; }
}

public class IndexHit
{
    public string Sku { get; init; } = "";
    public string Name { get; init; } = "";
    public double Score { get; init; }
}

public class SearchIndexerResponse
{
    public long Total { get; init; }
    public List<IndexHit> Hits { get; init; } = new();
}
