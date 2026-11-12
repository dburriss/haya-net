using System.Globalization;

namespace Shop.Billing.PaymentsApi;

public static class PaymentLimits
{
    public const long MinCents = 50;
    public const long MaxCents = 2_500_000;

    // Payments above 250.00 go through a Visa enrolment check before the gateway sees them.
    public const long ChallengeAboveCents = 25_000;

    public static bool NeedsAuthentication(long amountInCents) => amountInCents > ChallengeAboveCents;
}

public class PaymentValidator
{
    public string? Validate(string token, long amountInCents)
    {
        if (string.IsNullOrWhiteSpace(token)) return "token_missing";
        if (amountInCents < PaymentLimits.MinCents) return "amount_too_small";
        if (amountInCents > PaymentLimits.MaxCents) return "amount_too_large";
        return null;
    }
}

public static class OrderReference
{
    public static string From(string idempotencyKey) =>
        idempotencyKey.StartsWith("chk-", StringComparison.Ordinal) ? idempotencyKey["chk-".Length..] : idempotencyKey;
}

public static class Money
{
    public static string Decimal(long cents) => (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
}
