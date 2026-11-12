namespace Shop.Storefront.ContentCms;

public abstract record ContentEvent(string Subject, string Actor, DateTimeOffset At);

public record PagePublished(string Subject, string Actor, DateTimeOffset At, string Locale, int Revision) : ContentEvent(Subject, Actor, At);

public record BannerScheduled(string Subject, string Actor, DateTimeOffset At, DateTimeOffset StartsAt, DateTimeOffset EndsAt) : ContentEvent(Subject, Actor, At);

public record AssetRemoved(string Subject, string Actor, DateTimeOffset At) : ContentEvent(Subject, Actor, At);

public static class ContentEventNames
{
    public static string For(ContentEvent evt) => evt switch
    {
        PagePublished => "content.page.published",
        BannerScheduled => "content.banner.scheduled",
        AssetRemoved => "content.asset.removed",
        _ => "content.unknown"
    };
}
