namespace Shop.Storefront.MobileBff;

public record MobileResponse(int Status, object? Body, IReadOnlyDictionary<string, string>? Headers = null);

/// <summary>Route handlers for the mobile apps. Applies the version gate and the rate limit, then delegates.</summary>
public static class MobileBffEndpoints
{
    public static async Task<MobileResponse> GetProducts(MobileBff bff, AppVersionGate gate, DeviceRateLimiter limiter,
        DeviceInfo device, string category, DateTimeOffset now)
    {
        var early = Guard(gate, limiter, device, now);
        if (early is not null) return early;

        var items = await bff.ProductSummaries(category, now);
        return new MobileResponse(200, items);
    }

    public static async Task<MobileResponse> PostSignIn(MobileBff bff, DeviceInfo device, SignInRequest body, DateTimeOffset now)
    {
        var session = await bff.SignIn(body.Email, body.Password, now);
        return session is null
            ? new MobileResponse(401, new ErrorEnvelope("bad_credentials", "E-mail or password is wrong", null))
            : new MobileResponse(200, session);
    }

    public static async Task<MobileResponse> GetParcel(MobileBff bff, string orderId)
    {
        var view = await bff.TrackParcel(orderId);
        return new MobileResponse(200, ParcelMapper.ToCard(view));
    }

    private static MobileResponse? Guard(AppVersionGate gate, DeviceRateLimiter limiter, DeviceInfo device, DateTimeOffset now)
    {
        if (gate.Check(device.AppVersion) == VersionVerdict.UpgradeRequired)
            return new MobileResponse(426, ErrorEnvelope.From(new UpgradeRequiredException(device.AppVersion)));

        if (limiter.TryAcquire(device.DeviceId, now)) return null;

        var error = new RateLimitedException(limiter.RetryAfter);
        return new MobileResponse(429, ErrorEnvelope.From(error), new Dictionary<string, string> { ["Retry-After"] = "1" });
    }
}
