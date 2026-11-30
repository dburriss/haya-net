using System.Text;

namespace Shop.Storefront.ContentCms;

/// <summary>XML feed the old storefront polled. Replaced by the JSON placement endpoint.</summary>
[Obsolete("Use BannerMapper.ToSummary; the XML feed is only kept for the print-shop kiosks")]
public static class LegacyBannerFeed
{
    public static string ToXml(IEnumerable<Banner> banners)
    {
        var sb = new StringBuilder("<banners>");
        foreach (var b in banners) sb.Append($"<banner id=\"{b.Id}\" href=\"{b.Target}\">{b.Headline}</banner>");
        return sb.Append("</banners>").ToString();
    }
}

public static class PlacementNames
{
    public const string HomeHero = "home-hero";
    public const string CategoryTop = "category-top";
    public const string BasketStrip = "basket-strip";

    public static readonly IReadOnlyList<string> All = new[] { HomeHero, CategoryTop, BasketStrip };
}

public static class ContentExtensions
{
    public static string ToPlainText(this string html) =>
        System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ").Replace("  ", " ").Trim();

    public static int WordCount(this string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    public static bool IsLive(this Banner banner, DateTimeOffset now) => !banner.Hidden && banner.StartsAt <= now && now < banner.EndsAt;
}
