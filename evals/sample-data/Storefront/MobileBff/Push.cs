namespace Shop.Storefront.MobileBff;

public record PushPreference(string DeviceId, bool Promotions, bool OrderUpdates, TimeOnly QuietFrom, TimeOnly QuietUntil);

public class PushScheduler
{
    public bool MayNotifyNow(PushPreference preference, string category, TimeOnly localTime)
    {
        if (category == "order" && !preference.OrderUpdates) return false;
        if (category == "promo" && !preference.Promotions) return false;
        if (category == "order") return true;
        return !InQuietHours(preference, localTime);
    }

    // Quiet hours may wrap past midnight (22:00 to 08:00).
    public static bool InQuietHours(PushPreference preference, TimeOnly time) =>
        preference.QuietFrom <= preference.QuietUntil
            ? time >= preference.QuietFrom && time < preference.QuietUntil
            : time >= preference.QuietFrom || time < preference.QuietUntil;

    public static PushPreference Default(string deviceId) =>
        new(deviceId, Promotions: false, OrderUpdates: true, new TimeOnly(22, 0), new TimeOnly(8, 0));
}

public class DeepLinkParser
{
    private const string Scheme = "shop://";

    public DeepLink? Parse(string? uri)
    {
        if (uri is null || !uri.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)) return null;
        var segments = uri[Scheme.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments switch
        {
            ["product", var sku] => new DeepLink("product", sku),
            ["order", var id] => new DeepLink("order", id),
            ["category", var key] => new DeepLink("category", key),
            _ => null
        };
    }
}

public record DeepLink(string Screen, string Argument);
