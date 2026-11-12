namespace Shop.Catalog.SupplierFeed;

public enum ReceiptOutcome
{
    Kept,
    Duplicate,
    Refused
}

public record Receipt(string Fingerprint, int Bytes, ReceiptOutcome Outcome, string? Reason, DateTimeOffset At);

public record ReceiptSummary(string Fingerprint, string Outcome);

public record ReceiptSnapshot(IReadOnlyList<Receipt> Receipts, DateTimeOffset TakenAt);

public class ReceiptBook
{
    private readonly List<Receipt> _receipts = new();

    public void Add(Receipt receipt) => _receipts.Add(receipt);

    public Receipt? LastKept() => _receipts.LastOrDefault(r => r.Outcome == ReceiptOutcome.Kept);

    public int ConsecutiveRefusals()
    {
        var count = 0;
        for (var i = _receipts.Count - 1; i >= 0 && _receipts[i].Outcome == ReceiptOutcome.Refused; i--) count++;
        return count;
    }

    public ReceiptSnapshot Snapshot(TimeProvider clock) => new(_receipts.ToList(), clock.GetUtcNow());

    public static ReceiptSummary Summarise(Receipt receipt) => new(receipt.Fingerprint[..8], receipt.Outcome.ToString());
}
