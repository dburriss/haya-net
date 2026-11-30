using System.Security.Cryptography;
using System.Text;

namespace Shop.Billing.PaymentGateway;

public record WebhookEnvelope(string EventId, string Type, string ChargeRef, long SentAtUnix, string RawBody, string Signature);

public enum WebhookOutcome
{
    Accepted,
    BadSignature,
    TooOld,
    Duplicate,
    Ignored
}

/// <summary>Checks a provider callback before anything in it is trusted.</summary>
public class WebhookVerifier(StripeOptions options)
{
    public WebhookOutcome Verify(WebhookEnvelope envelope, DateTimeOffset now)
    {
        var age = now.ToUnixTimeSeconds() - envelope.SentAtUnix;
        if (age > options.WebhookToleranceSeconds) return WebhookOutcome.TooOld;

        var expected = Sign($"{envelope.SentAtUnix}.{envelope.RawBody}");
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(envelope.Signature))
            ? WebhookOutcome.Accepted
            : WebhookOutcome.BadSignature;
    }

    public string Sign(string payload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(options.WebhookSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}

/// <summary>Applies provider callbacks to our own charge records, once per event id.</summary>
public class WebhookProcessor(WebhookVerifier verifier, ChargeRepository charges)
{
    private readonly HashSet<string> _seen = [];

    public async Task<WebhookOutcome> Process(WebhookEnvelope envelope, DateTimeOffset now)
    {
        var outcome = verifier.Verify(envelope, now);
        if (outcome != WebhookOutcome.Accepted) return outcome;
        if (!_seen.Add(envelope.EventId)) return WebhookOutcome.Duplicate;

        switch (envelope.Type)
        {
            case "charge.refunded":
                await charges.SetStatus(envelope.ChargeRef, ChargeStatus.Refunded);
                return WebhookOutcome.Accepted;
            case "charge.dispute.created":
                await charges.SetStatus(envelope.ChargeRef, ChargeStatus.Disputed);
                return WebhookOutcome.Accepted;
            default:
                return WebhookOutcome.Ignored;
        }
    }
}
