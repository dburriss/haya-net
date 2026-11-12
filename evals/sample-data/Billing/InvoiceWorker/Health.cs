namespace Shop.Billing.InvoiceWorker;

public record WorkerHealth(bool Ok, int StalledOrders, int InFlight, int Parked);

public class WorkerHealthCheck(StalledInvoiceDetector stalled, PoisonTracker poison, DeadLetterBox box)
{
    public WorkerHealth Check(DateTimeOffset now)
    {
        var stalledNow = stalled.Stalled(now).Count;
        return new WorkerHealth(stalledNow == 0 && box.Parked.Count == 0, stalledNow, poison.InFlight, box.Parked.Count);
    }
}
