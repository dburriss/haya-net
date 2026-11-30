namespace Shop.Billing.InvoiceWorker;

public record StalledOrder(string OrderId, DateTimeOffset FirstSeen, long ExpectedCents, long CapturedCents);

/// <summary>An order whose capture never shows up in the ledger stays "waiting"; after a while someone should look.</summary>
public class StalledInvoiceDetector(InvoicingOptions options)
{
    private readonly Dictionary<string, DateTimeOffset> _firstSeen = new();

    public void Waiting(string orderId, DateTimeOffset now) => _firstSeen.TryAdd(orderId, now);

    public void Resolved(string orderId) => _firstSeen.Remove(orderId);

    public IReadOnlyList<string> Stalled(DateTimeOffset now) =>
        _firstSeen.Where(kv => now - kv.Value > TimeSpan.FromHours(options.StalledAlertAfterHours)).Select(kv => kv.Key).OrderBy(x => x).ToList();
}
