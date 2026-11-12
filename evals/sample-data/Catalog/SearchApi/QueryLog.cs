namespace Shop.Catalog.SearchApi;

public record LoggedQuery(string Normalized, long Total, bool UsedTypoPass, DateTimeOffset At);

public class QueryLog(int capacity = 1_000)
{
    private readonly LinkedList<LoggedQuery> _recent = new();

    public void Add(LoggedQuery query)
    {
        _recent.AddFirst(query);
        while (_recent.Count > capacity) _recent.RemoveLast();
    }

    public IReadOnlyList<string> TopNoResultQueries(int take) =>
        _recent
            .Where(q => q.Total == 0)
            .GroupBy(q => q.Normalized)
            .OrderByDescending(g => g.Count())
            .Take(take)
            .Select(g => g.Key)
            .ToList();

    public double TypoPassShare() =>
        _recent.Count == 0 ? 0 : _recent.Count(q => q.UsedTypoPass) / (double)_recent.Count;
}
