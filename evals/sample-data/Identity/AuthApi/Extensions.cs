using System.Collections.Concurrent;

namespace Shop.Identity.AuthApi;

public static class StringExtensions
{
    public static string Truncate(this string value, int max) => value.Length <= max ? value : value[..max];

    public static bool EqualsIgnoreCase(this string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    public static string EmailDomain(this string email)
    {
        var at = email.LastIndexOf('@');
        return at < 0 ? "" : email[(at + 1)..];
    }
}

public static class TimeExtensions
{
    public static bool IsBefore(this DateTimeOffset value, DateTimeOffset other) => value < other;

    public static DateTimeOffset RoundDownToMinute(this DateTimeOffset value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Offset);
}

public static class EnumerableExtensions
{
    public static IEnumerable<IReadOnlyList<T>> InBatches<T>(this IEnumerable<T> source, int size)
    {
        var batch = new List<T>(size);
        foreach (var item in source)
        {
            batch.Add(item);
            if (batch.Count < size) continue;
            yield return batch;
            batch = new List<T>(size);
        }
        if (batch.Count > 0) yield return batch;
    }
}

/// <summary>Remembers which user a validated access token belongs to, to skip repeated lookups.</summary>
public class ClaimsCache(Func<DateTimeOffset> clock)
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(45);
    private readonly ConcurrentDictionary<string, (string UserId, DateTimeOffset StoredAt)> _entries = new();

    public bool TryGet(string tokenId, out string userId)
    {
        userId = "";
        if (!_entries.TryGetValue(tokenId, out var entry)) return false;
        if (clock() - entry.StoredAt > Ttl)
        {
            _entries.TryRemove(tokenId, out _);
            return false;
        }
        userId = entry.UserId;
        return true;
    }

    public void Put(string tokenId, string userId) => _entries[tokenId] = (userId, clock());
}
