namespace Shop.Storefront.ContentCms;

public static class PublishPurge
{
    // Purging the edge is rate limited by the CDN, so a publish clears the origin cache only.
    public static readonly PurgeTargets Targets = PurgeTargets.Origin;
}

public static class StaleWindow
{
    public static TimeSpan WorstCase(PurgeTargets purged)
    {
        var stale = TimeSpan.Zero;
        if (!purged.HasFlag(PurgeTargets.Edge))
            stale += EdgeCacheRule.LongestAge + RevalidationRule.Window;
        if (!purged.HasFlag(PurgeTargets.Origin))
            stale += OriginCacheRule.LongestAge;
        return stale;
    }
}

/// <summary>The longest a visitor can still be shown the previous version of a landing page after it was published.</summary>
public static class VisitorStaleness
{
    public static TimeSpan AfterPublish => StaleWindow.WorstCase(PublishPurge.Targets);
}
