namespace Shop.Billing.RefundService;

public record RefundHealth(bool Ok, int AwaitingApproval, int Stuck);

public class RefundHealthProbe(ApprovalQueue queue, StuckRefundJob stuck)
{
    // More than a handful of stuck refunds means the ledger is not accepting reversals.
    private const int StuckAlarm = 5;

    public async Task<RefundHealth> Probe(DateTimeOffset now)
    {
        var stuckIds = await stuck.Find(now);
        return new RefundHealth(stuckIds.Count < StuckAlarm, queue.Waiting(now).Count, stuckIds.Count);
    }
}
