namespace Shop.Ordering.CheckoutApi;

public record CheckoutRequest(string BasketId, string PaymentToken, long AmountCents);

public enum CheckoutStatus
{
    Completed,
    Declined,
    NeedsStepUp,
    Invalid
}

public record CheckoutResult(CheckoutStatus Status, string? OrderId, string? Message)
{
    public static CheckoutResult Invalid(string message) => new(CheckoutStatus.Invalid, null, message);
    public static CheckoutResult Declined(string message) => new(CheckoutStatus.Declined, null, message);
    public static CheckoutResult StepUp() => new(CheckoutStatus.NeedsStepUp, null, "Additional authentication required");
    public static CheckoutResult Completed(string orderId) => new(CheckoutStatus.Completed, orderId, null);
}

public record PaymentOutcome(bool Authorised, string? Reference, string? FailureCode);

/// <summary>What the fraud score means for a checkout.</summary>
public class FraudPolicy
{
    public double DeclineAt { get; init; } = 0.85;
    public double ChallengeAt { get; init; } = 0.60;
    public long SkipScoringBelowCents { get; init; } = 1500;

    public FraudVerdict Judge(double score) =>
        score >= DeclineAt ? FraudVerdict.Decline
        : score >= ChallengeAt ? FraudVerdict.Challenge
        : FraudVerdict.Allow;

    public bool NeedsScoring(long amountCents) => amountCents >= SkipScoringBelowCents;
}

public enum FraudVerdict
{
    Allow,
    Challenge,
    Decline
}
