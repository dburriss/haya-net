namespace Shop.Billing.PaymentGateway;

/// <summary>An authorisation id is `{network}:{provider id}` so a later capture or refund goes back to the same provider.</summary>
public record Authorisation(string Id, bool Approved, string? DeclineCode, DateTimeOffset ExpiresAt);

public record Charge(string Id, string OrderId, long AmountCents, bool Succeeded);

public record Refund(string Id, string ChargeId, bool Succeeded);

public static class Networks
{
    public const string Stripe = "stripe";
    public const string Visa = "visa";

    public static string Tag(string network, string providerId) => $"{network}:{providerId}";

    public static PaymentRef Ref(string tagged) => PaymentRef.Parse(tagged, Stripe);

    public static (string Network, string Id) Split(string tagged)
    {
        var at = tagged.IndexOf(':');
        return at < 0 ? (Stripe, tagged) : (tagged[..at], tagged[(at + 1)..]);
    }
}
