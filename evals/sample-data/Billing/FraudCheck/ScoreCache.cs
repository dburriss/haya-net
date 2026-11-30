namespace Shop.Billing.FraudCheck;

/// <summary>Checkout asks twice for the same basket (before and after the address step). The second answer comes from here.</summary>
public class ScoreCache(FraudOptions options)
{
    private readonly Dictionary<string, (double Score, DateTimeOffset At)> _entries = new();

    public double? Find(string basketId, DateTimeOffset now)
    {
        if (!_entries.TryGetValue(basketId, out var hit)) return null;
        if (now - hit.At > TimeSpan.FromSeconds(options.ScoreCacheSeconds))
        {
            _entries.Remove(basketId);
            return null;
        }
        return hit.Score;
    }

    public void Put(string basketId, double score, DateTimeOffset now) => _entries[basketId] = (score, now);

    public int Size => _entries.Count;
}
