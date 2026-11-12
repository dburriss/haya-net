namespace Shop.Billing.LedgerService;

public record LedgerLineView(string Account, string Side, string Amount);

/// <summary>Shape returned to finance tooling.</summary>
public record LedgerEntryView(string Reference, string OrderId, IReadOnlyList<LedgerLineView> Lines);

/// <summary>Flat row used by the archive export.</summary>
public record LedgerEntrySnapshot(string Reference, string OrderId, long DebitCents, long CreditCents, int LineCount);

public static class EntryMapper
{
    public static LedgerEntryView ToView(LedgerEntry entry) =>
        new(entry.Reference, entry.OrderId, entry.Lines.Select(l => new LedgerLineView(l.Account, l.Side.ToString(), Format(l.AmountCents))).ToList());

    public static LedgerEntrySnapshot ToSnapshot(LedgerEntry entry) =>
        new(entry.Reference, entry.OrderId, entry.Debits, entry.Credits, entry.Lines.Count);

    public static LedgerServiceReply ToReply(bool posted, string? problem = null) =>
        new() { Posted = posted, Duplicate = !posted && problem is null, Problem = problem };

    private static string Format(long cents) => (cents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
