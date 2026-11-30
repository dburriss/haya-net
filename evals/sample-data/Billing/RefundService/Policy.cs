namespace Shop.Billing.RefundService;

public enum RefundVerdict
{
    Allowed,
    NeedsApproval,
    Rejected
}

public class RefundPolicy
{
    // Above 1,000.00 a person in finance has to sign off before any money moves.
    public const long ApprovalAboveCents = 100_000;

    private static readonly HashSet<string> Reasons = new(StringComparer.OrdinalIgnoreCase)
    {
        "requested_by_customer", "faulty", "duplicate", "fraudulent"
    };

    public RefundVerdict Judge(string reason, long amountInCents)
    {
        if (amountInCents <= 0 || !Reasons.Contains(reason)) return RefundVerdict.Rejected;
        return amountInCents > ApprovalAboveCents ? RefundVerdict.NeedsApproval : RefundVerdict.Allowed;
    }
}
