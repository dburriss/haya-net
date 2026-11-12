namespace Shop.Storefront.ContentCms;

/// <summary>Banner as the storefront API serves it. Not the same shape as the summaries other teams keep.</summary>
public record BannerSummary(string Id, string Headline, string Href, int Slot);

public record BannerSnapshot(string Id, string Headline, string Target, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool Hidden);

public record BannerView(BannerSummary Summary, bool EndingSoon);

public static class BannerMapper
{
    private static readonly TimeSpan EndingSoonWindow = TimeSpan.FromHours(24);

    public static BannerSummary ToSummary(Banner banner, int slot) => new(banner.Id, banner.Headline, banner.Target, slot);

    public static BannerSnapshot ToSnapshot(Banner banner) =>
        new(banner.Id, banner.Headline, banner.Target, banner.StartsAt, banner.EndsAt, banner.Hidden);

    public static IReadOnlyList<BannerView> ToViews(IReadOnlyList<Banner> banners, DateTimeOffset now) =>
        banners.Select((b, i) => new BannerView(ToSummary(b, i + 1), b.EndsAt - now <= EndingSoonWindow)).ToList();
}

public static class PageMapper
{
    public static LandingPage ToLanding(PageDraft draft) => new(draft.Slug, draft.Title, draft.Body);

    public static PageRevision ToRevision(PageDraft draft, int number, DateTimeOffset now) =>
        new(0, draft.Slug, draft.Locale, number, draft.Title, draft.Body, draft.Author, now);
}
