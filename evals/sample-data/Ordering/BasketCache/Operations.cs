namespace Shop.Ordering.BasketCache;

public record RedisSettings(int Database, int MaxMemoryMb, string MaxMemoryPolicy, bool Persistence);

public static class RedisProfiles
{
    public static readonly RedisSettings Dev = new(2, 128, "allkeys-lru", false);
    public static readonly RedisSettings Prod = new(0, 4096, BasketCache.Policy.MaxMemoryPolicy, true);

    public static IEnumerable<string> ConfigLines(RedisSettings s) => new[]
    {
        $"maxmemory {s.MaxMemoryMb}mb",
        $"maxmemory-policy {s.MaxMemoryPolicy}",
        $"appendonly {(s.Persistence ? "yes" : "no")}"
    };
}

public record KeyStats(string Pattern, long Keys, double AverageBytes);

/// <summary>Capacity estimate from the number of active baskets; used when sizing the instance.</summary>
public static class CapacityModel
{
    public const int AverageBasketBytes = 2_400;
    public const double Overhead = 1.35;

    public static long BytesFor(long activeBaskets) => (long)(activeBaskets * AverageBasketBytes * Overhead);

    public static long MegabytesFor(long activeBaskets) => BytesFor(activeBaskets) / (1024 * 1024) + 1;
}

public static class KeyNaming
{
    public static string Basket(string basketId) => BasketCache.Basket.For(basketId);

    public static string Owner(string customerId) => BasketCache.Owner.For(customerId);

    public static string Lock(string basketId) => BasketCache.CheckoutLock.For(basketId);

    public static bool IsBasketKey(string key) => key.StartsWith("basket:", StringComparison.Ordinal);
}

public static class TtlRules
{
    public static TimeSpan For(KeyPattern pattern) =>
        pattern.Eviction == EvictionPolicy.SlidingExpiry ? BasketCache.Policy.SlidingTtl : BasketCache.Policy.LockTtl;

    public static bool ShouldRefreshOnRead(KeyPattern pattern) => false;

    public static bool ShouldRefreshOnWrite(KeyPattern pattern) => pattern.Eviction == EvictionPolicy.SlidingExpiry;
}

public static class MigrationNotes
{
    public static readonly string[] History =
    [
        "2023-04 moved from hash per basket to a single JSON string",
        "2023-09 added the owner index key",
        "2024-02 added the short lived checkout lock"
    ];

    [Obsolete("The hash layout was retired in 2023-04.")]
    public static string LegacyHashKey(string basketId) => $"basket-h:{basketId}";
}

public static class Sentinel
{
    public static readonly string[] Endpoints = ["sentinel-1:26379", "sentinel-2:26379", "sentinel-3:26379"];
    public const string MasterName = "basket-cache";
    public const int Quorum = 2;
}

public static class EvictionNotes
{
    public static IEnumerable<string> Explain() => BasketCache.All.Select(k =>
        $"{k.Pattern}: {k.Eviction} after {TtlRules.For(k).TotalHours:0.##} h");
}

public record CommandLimit(string Command, int PerSecond);

public static class SlowLogSettings
{
    public const int ThresholdMicroseconds = 10_000;
    public const int MaxLength = 256;
}

public static class AclUsers
{
    public static readonly string[] BasketApi = ["+get", "+set", "+del", "+expire", "~basket:*", "~basket-owner:*", "~basket-lock:*"];
    public static readonly string[] Ops = ["+info", "+scan", "+memory", "+config|get"];

    public static string Rule(string user, IEnumerable<string> permissions) => $"user {user} on >secret {string.Join(" ", permissions)}";
}

public static class KeyScan
{
    public static string MatchFor(KeyPattern pattern) => pattern.Pattern[..pattern.Pattern.IndexOf('{')] + "*";

    public static IEnumerable<string> AllMatches() => BasketCache.All.Select(MatchFor);
}

public static class ExpiryAudit
{
    public static bool LooksOrphaned(long ttlSeconds) => ttlSeconds == -1;

    public static bool AboutToExpire(long ttlSeconds, TimeSpan within) => ttlSeconds >= 0 && ttlSeconds <= within.TotalSeconds;
}

public static class MemoryBudget
{
    public const double WarnAtFraction = 0.75;
    public const double CriticalAtFraction = 0.9;

    public static string Level(long used, long max) => ((double)used / max) switch
    {
        >= CriticalAtFraction => "critical",
        >= WarnAtFraction => "warn",
        _ => "ok"
    };
}

public static class FailoverNotes
{
    public static readonly TimeSpan DownAfter = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan FailoverTimeout = TimeSpan.FromSeconds(30);

    public static string Describe() => $"down-after {DownAfter.TotalSeconds}s, failover-timeout {FailoverTimeout.TotalSeconds}s, quorum {Sentinel.Quorum}";
}
