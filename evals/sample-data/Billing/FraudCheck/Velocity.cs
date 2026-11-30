namespace Shop.Billing.FraudCheck;

/// <summary>Counts orders per customer in a sliding window; too many in a short time is a card testing pattern.</summary>
public class VelocityTracker(FraudOptions options)
{
    private readonly Dictionary<string, Queue<DateTimeOffset>> _seen = new();

    public bool Record(string customerId, DateTimeOffset now)
    {
        if (!_seen.TryGetValue(customerId, out var times)) _seen[customerId] = times = new Queue<DateTimeOffset>();

        var window = TimeSpan.FromMinutes(options.VelocityWindowMinutes);
        while (times.Count > 0 && now - times.Peek() > window) times.Dequeue();
        times.Enqueue(now);
        return times.Count > options.VelocityMaxOrders;
    }

    public int Tracked => _seen.Count;
}

public static class CountryRules
{
    public static bool IsBlocked(string? country, FraudOptions options) =>
        country is not null && options.BlockedCountries.Contains(country, StringComparer.OrdinalIgnoreCase);
}
