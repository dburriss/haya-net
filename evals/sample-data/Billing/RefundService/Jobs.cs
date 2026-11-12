namespace Shop.Billing.RefundService;

/// <summary>Drops approvals nobody picked up in time; the customer is told the refund was not approved.</summary>
public class ApprovalExpiryJob(ApprovalQueue queue, RefundEventTrail trail)
{
    public int Run(DateTimeOffset now)
    {
        var expired = queue.Waiting(now.AddYears(-10)).Where(i => queue.HasExpired(i, now)).ToList();
        foreach (var item in expired) trail.Record(new RefundParked(item.ChargeId, "approval_expired", now));
        return queue.DropExpired(now);
    }
}

/// <summary>Finds refunds the provider completed but whose ledger reversal never got confirmed.</summary>
public class StuckRefundJob(RefundRepository repository, RefundOptions options)
{
    public async Task<IReadOnlyList<string>> Find(DateTimeOffset now) =>
        await repository.StuckBefore(now - TimeSpan.FromMinutes(options.StuckAfterMinutes));

    public async Task MarkResolved(IEnumerable<string> refundIds)
    {
        foreach (var id in refundIds) await repository.Complete(id);
    }
}
