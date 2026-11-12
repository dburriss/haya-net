using System.Collections.Concurrent;

namespace Shop.Storefront.ContentCms;

public record Banner(string Id, string Headline, string Target, string Placement, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int Priority, bool Hidden);

public record LandingPage(string Slug, string Title, string Body);

public class BannerScheduler
{
    // A placement shows at most this many banners at once. Lower priority numbers are shown first.
    public const int MaxPerPlacement = 5;

    public IReadOnlyList<Banner> Live(IEnumerable<Banner> banners, DateTimeOffset now) =>
        banners
            .Where(b => !b.Hidden && b.StartsAt <= now && now < b.EndsAt)
            .OrderBy(b => b.Priority)
            .ThenBy(b => b.StartsAt)
            .Take(MaxPerPlacement)
            .ToList();
}

public class BannerCache
{
    // Edits made in the CMS reach the storefront once the cached placement is older than this.
    public static readonly TimeSpan Ttl = TimeSpan.FromSeconds(90);

    private readonly ConcurrentDictionary<string, (DateTimeOffset StoredAt, IReadOnlyList<Banner> Banners)> _entries = new();

    public bool TryGet(string placement, DateTimeOffset now, out IReadOnlyList<Banner> banners)
    {
        if (_entries.TryGetValue(placement, out var entry) && now - entry.StoredAt < Ttl)
        {
            banners = entry.Banners;
            return true;
        }

        banners = Array.Empty<Banner>();
        return false;
    }

    public void Put(string placement, IReadOnlyList<Banner> banners, DateTimeOffset now) =>
        _entries[placement] = (now, banners);
}
