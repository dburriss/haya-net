using System.Globalization;

namespace Shop.Storefront.WebShop;

public record SessionState(DateTimeOffset StartedAt, DateTimeOffset LastSeen);

public class SessionPolicy
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan AbsoluteLimit = TimeSpan.FromHours(12);

    public SessionState Start(DateTimeOffset now) => new(now, now);

    public SessionState Touch(SessionState session, DateTimeOffset now) => session with { LastSeen = now };

    // A session ends when it has been idle too long, or when it is older than the absolute limit whatever it did.
    public bool IsExpired(SessionState session, DateTimeOffset now) =>
        now - session.LastSeen > IdleTimeout || now - session.StartedAt > AbsoluteLimit;
}

public class CheckoutJourney
{
    private const int MaxItemsPerOrder = 99;

    public string? BlockReason(BasketSummary summary)
    {
        if (summary.Lines.Count == 0) return "Your basket is empty";
        if (summary.Lines.Any(l => l.Stale)) return "Prices are being refreshed, please review your basket";
        if (summary.Lines.Sum(l => l.Quantity) > MaxItemsPerOrder) return $"Orders are limited to {MaxItemsPerOrder} items";
        return null;
    }
}

public record CatalogPage(string? Category, PageRequest Request, IReadOnlyList<ProductCard> Products, long Total)
{
    public static CatalogPage Empty(PageRequest request) => new(null, request, Array.Empty<ProductCard>(), 0);
}

public record ProductCard(string Sku, string Name, string Price, bool InStock)
{
    public static ProductCard From(ProductDto product) =>
        new(product.Sku, product.Name, Money.Format(product.PriceCents, product.Currency), product.StockOnHand > 0);
}

public record BasketView(string BasketId, int Items, string Total, bool HasStaleLines)
{
    public static BasketView From(BasketSummary summary) =>
        new(summary.BasketId, summary.Lines.Sum(l => l.Quantity), Money.Format(summary.TotalCents, summary.Currency), summary.Lines.Any(l => l.Stale));
}

public record SignInOutcome(bool Succeeded, SessionState? Session, string? AccessToken, string? Reason)
{
    public static SignInOutcome Accepted(SessionState session, string accessToken) => new(true, session, accessToken, null);

    public static SignInOutcome Rejected(string? reason) => new(false, null, null, reason ?? "Sign-in failed");
}

public record CheckoutOutcome(string Status, string? OrderId, string? Message)
{
    public static CheckoutOutcome Placed(string orderId) => new("placed", orderId, null);

    public static CheckoutOutcome Blocked(string reason) => new("blocked", null, reason);

    public static CheckoutOutcome Failed(string reason) => new("failed", null, reason);

    public static CheckoutOutcome SignInRequired() => new("sign_in_required", null, "Please sign in again");
}

public static class Money
{
    public static string Format(long cents, string currency) =>
        $"{(cents / 100m).ToString("0.00", CultureInfo.InvariantCulture)} {currency}";
}
