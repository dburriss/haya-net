namespace Shop.Billing.PaymentsApi;

/// <summary>What support sees in the back office list.</summary>
public record PaymentSummary(string AttemptId, string OrderId, string Amount, string State);

/// <summary>Full row as stored, used by the reconciliation export.</summary>
public record PaymentSnapshot(string AttemptId, string OrderId, string IdempotencyKey, long AmountCents, string TokenTail, string State, DateTimeOffset StartedAt);

/// <summary>Public view returned to partners who poll for the outcome of a payment.</summary>
public record PaymentView(string Id, string Status, string? FailureCode);

public static class PaymentMapper
{
    public static PaymentSummary ToSummary(PaymentAttemptRow row) =>
        new(row.AttemptId, row.OrderId, Money.Decimal(row.AmountCents), row.State.ToString());

    public static PaymentSnapshot ToSnapshot(PaymentAttemptRow row) =>
        new(row.AttemptId, row.OrderId, row.IdempotencyKey, row.AmountCents, row.TokenTail, row.State.ToString(), row.StartedAt);

    public static PaymentView ToView(string attemptId, PaymentResult result) =>
        new(attemptId, result.Authorised ? "authorised" : "declined", result.FailureCode);

    public static PaymentAttemptRow NewAttempt(PaymentRequest request, string orderId, DateTimeOffset now) =>
        new(AttemptIds.Next(now), orderId, request.IdempotencyKey, request.AmountCents, TokenMask.Tail(request.Token), AttemptState.Started, now);
}

public static class AttemptIds
{
    public static string Next(DateTimeOffset now) => $"att_{now:yyyyMMddHHmmss}_{Random.Shared.Next(100_000, 999_999)}";
}

public static class TokenMask
{
    // Only the last four characters of a card token ever reach the database or the logs.
    public static string Tail(string token) => token.Length <= 4 ? token : token[^4..];

    public static string ForLog(string token) => "****" + Tail(token);
}
