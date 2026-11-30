namespace Shop.Storefront.MobileBff;

/// <summary>Payload of the v1 product list that apps before 4.0 still parse.</summary>
[Obsolete("Only served to app builds below 4.2, which are refused by the version gate")]
public record LegacyProductPayload(string Id, string Name, string PriceText);

public static class LegacyPayloads
{
    public static string PriceText(long cents) => $"EUR {cents / 100}.{cents % 100:00}";
}

public static class HeaderNames
{
    public const string AppVersion = "X-App-Version";
    public const string DeviceId = "X-Device-Id";
    public const string Platform = "X-Platform";
}

public static class MobileExtensions
{
    public static DeviceInfo ToDevice(this IReadOnlyDictionary<string, string> headers) => new()
    {
        DeviceId = headers.GetValueOrDefault(HeaderNames.DeviceId, ""),
        Platform = headers.GetValueOrDefault(HeaderNames.Platform, "ios"),
        AppVersion = headers.GetValueOrDefault(HeaderNames.AppVersion, "")
    };

    public static string Redact(this string token) => token.Length <= 8 ? "****" : token[..4] + "…" + token[^4..];
}
