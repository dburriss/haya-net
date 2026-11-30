namespace Shop.Billing.RefundService;

/// <summary>Rule for how late after the charge a refund is still taken.</summary>
public class RefundWindow(RefundOptions options)
{
    public bool IsOpen(DateTimeOffset chargedAt, DateTimeOffset now) => now - chargedAt <= TimeSpan.FromDays(options.WindowDays);

    public DateTimeOffset LastDay(DateTimeOffset chargedAt) => chargedAt.AddDays(options.WindowDays);
}

/// <summary>Partial refunds add up: the total may never exceed what was charged.</summary>
public static class RefundBalance
{
    public static long Remaining(long chargedCents, IEnumerable<long> alreadyRefundedCents) =>
        Math.Max(0, chargedCents - alreadyRefundedCents.Sum());

    public static string? Check(long requestedCents, long remainingCents) =>
        requestedCents > remainingCents ? "exceeds_charge" : null;
}
