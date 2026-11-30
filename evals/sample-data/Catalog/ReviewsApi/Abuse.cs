namespace Shop.Catalog.ReviewsApi;

/// <summary>Sliding counters per customer. Stops a script from flooding the moderation queue.</summary>
public class SubmissionThrottle(RateLimitOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, List<DateTimeOffset>> _seen = new();

    public bool TryAllow(string customerId)
    {
        if (!options.Enabled) return true;

        var now = clock.GetUtcNow();
        var times = _seen.TryGetValue(customerId, out var existing) ? existing : _seen[customerId] = new List<DateTimeOffset>();
        times.RemoveAll(t => now - t > TimeSpan.FromDays(1));

        if (times.Count >= options.PerDay) return false;
        if (times.Count(t => now - t <= TimeSpan.FromHours(1)) >= options.PerHour) return false;

        times.Add(now);
        return true;
    }
}
