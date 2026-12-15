namespace Shop.Billing.Contracts;

public enum Side
{
    Debit,
    Credit
}

public record LedgerLine(string Account, Side Side, long AmountCents);

public record LedgerEntry(string Reference, string OrderId, IReadOnlyList<LedgerLine> Lines)
{
    public static LedgerEntry Simple(string reference, string orderId, string debit, string credit, long amountCents) =>
        new(reference, orderId, new[] { new LedgerLine(debit, Side.Debit, amountCents), new LedgerLine(credit, Side.Credit, amountCents) });

    public long Debits => Lines.Where(l => l.Side == Side.Debit).Sum(l => l.AmountCents);
    public long Credits => Lines.Where(l => l.Side == Side.Credit).Sum(l => l.AmountCents);

    public IReadOnlySet<string> Accounts => Lines.Select(l => l.Account).ToHashSet(StringComparer.Ordinal);

    public long Net(string account) =>
        Lines.Where(l => l.Account == account).Sum(l => l.Side == Side.Debit ? l.AmountCents : -l.AmountCents);

    public LedgerEntry Reversal(string reference) =>
        new(reference, OrderId, Lines.Select(l => l with { Side = l.Side == Side.Debit ? Side.Credit : Side.Debit }).ToList());
}
