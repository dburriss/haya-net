namespace Shop.Catalog.SearchApi;

/// <summary>A hit as the results page shows it, with the matched words marked.</summary>
public record HitView(string Sku, string Title, string Score, bool Weak);

public record SearchSnapshot(string Query, long Total, DateTimeOffset TakenAt);

public record SearchSummary(string Query, long Total);

public class HitMapper(RankingOptions ranking)
{
    public HitView ToView(SearchHit hit, string normalizedQuery) =>
        new(hit.Sku, Mark(hit.Name, normalizedQuery), hit.Score.ToString("0.00"), hit.Score < ranking.MinimumScore);

    public SearchSnapshot ToSnapshot(SearchResult result, TimeProvider clock) =>
        new(result.Query, result.Total, clock.GetUtcNow());

    public SearchSummary ToSummary(SearchResult result) => new(result.Query, result.Total);

    private static string Mark(string text, string query)
    {
        foreach (var word in query.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            if (at >= 0) text = text.Insert(at + word.Length, "</em>").Insert(at, "<em>");
        }
        return text;
    }
}
