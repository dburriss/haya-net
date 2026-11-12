using System.Collections.Concurrent;
using System.Globalization;

namespace Shop.Storefront.MobileBff;

public record MobileProductSummary(string Sku, string Title, string Teaser, string Price)
{
    private const int MaxTeaserLength = 160;

    public static MobileProductSummary From(ProductDto product)
    {
        var text = product.Description.Trim();
        var teaser = text.Length <= MaxTeaserLength ? text : text[..(MaxTeaserLength - 3)] + "...";
        return new(product.Sku, product.Name.Trim(), teaser, (product.PriceCents / 100m).ToString("0.00", CultureInfo.InvariantCulture));
    }
}

public class ProductSummaryCache
{
    // Catalogue summaries are reused for five minutes, then the next request goes back to CatalogApi.
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (DateTimeOffset StoredAt, IReadOnlyList<MobileProductSummary> Items)> _entries = new();

    public bool TryGet(string category, DateTimeOffset now, out IReadOnlyList<MobileProductSummary> items)
    {
        if (_entries.TryGetValue(category, out var entry) && now - entry.StoredAt < Ttl)
        {
            items = entry.Items;
            return true;
        }

        items = Array.Empty<MobileProductSummary>();
        return false;
    }

    public void Put(string category, IReadOnlyList<MobileProductSummary> items, DateTimeOffset now) =>
        _entries[category] = (now, items);
}

public record MobileSession(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt);

public class TokenSession
{
    // The access token is replaced once it has less than a minute left, so a call never leaves with a token about to lapse.
    public static readonly TimeSpan RefreshWithin = TimeSpan.FromSeconds(60);

    public MobileSession Issue(string accessToken, string refreshToken, DateTimeOffset now, int expiresInSeconds) =>
        new(accessToken, refreshToken, now.AddSeconds(expiresInSeconds));

    public bool NeedsRefresh(MobileSession session, DateTimeOffset now) => session.ExpiresAt - now <= RefreshWithin;

    public bool IsLapsed(MobileSession session, DateTimeOffset now) => now >= session.ExpiresAt;

    public MobileSession Lapse(MobileSession session, DateTimeOffset now) => session with { ExpiresAt = now };
}

public record OrderPlacement(bool Succeeded, string? OrderId, string? Reason)
{
    public static OrderPlacement Placed(string orderId) => new(true, orderId, null);

    public static OrderPlacement Refused(string reason) => new(false, null, reason);
}

public record ParcelView(string OrderId, string Stage, string EstimatedDelivery);
