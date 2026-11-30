namespace Shop.Billing.LedgerService;

public record LedgerHealth(bool Ok, int OutboxWaiting, string Detail);

public class LedgerHealthCheck(PostedEventOutbox outbox, RecentReferences recent)
{
    // An outbox that keeps growing means the bus publisher is stuck.
    private const int OutboxAlarm = 500;

    public LedgerHealth Check()
    {
        var waiting = outbox.Waiting;
        return waiting > OutboxAlarm
            ? new LedgerHealth(false, waiting, "outbox backlog")
            : new LedgerHealth(true, waiting, $"{recent.Count} recent references");
    }
}
