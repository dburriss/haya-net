namespace Shop.Ordering.BasketCache;

public enum EvictionPolicy
{
    SlidingExpiry,
    FixedExpiry
}

public record KeyPattern(string Pattern, string Holds, EvictionPolicy Eviction)
{
    public string For(string id) => Pattern[..Pattern.IndexOf('{')] + id;
}

public record CachePolicy(TimeSpan SlidingTtl, TimeSpan LockTtl, string MaxMemoryPolicy);

public static class KeySpaceDocs
{
    public static IEnumerable<string> Describe() =>
        BasketCache.All.Select(k => $"{k.Pattern} -> {k.Holds} ({k.Eviction})");
}
