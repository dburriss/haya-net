namespace Shop.Storefront.ContentCms;

/// <summary>Where a published page is cached on its way to the visitor.</summary>
[Flags]
public enum PurgeTargets
{
    None = 0,
    Origin = 1,
    Edge = 2
}

public static class EdgeCacheRule
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(120);

    // Each edge node adds a random share of the max age so that they do not all refresh together.
    public const int JitterPercent = 10;

    public static TimeSpan LongestAge => MaxAge + MaxAge * JitterPercent / 100;
}

public static class OriginCacheRule
{
    public const int EdgeMultiples = 3;

    public static TimeSpan LongestAge => EdgeCacheRule.MaxAge * EdgeMultiples;
}

public static class RevalidationRule
{
    // After its max age an edge node may keep serving the old copy while it fetches a new one.
    public const int WindowMs = 45_000;

    public static TimeSpan Window => TimeSpan.FromMilliseconds(WindowMs);
}
