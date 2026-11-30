namespace Shop.Billing.LedgerService;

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
}

public record LedgerRow(string Reference, string Account, Side Side, long AmountCents);

public static class ChartOfAccounts
{
    public static readonly IReadOnlySet<string> Known = new HashSet<string>
    {
        "clearing:card",
        "receivable:orders",
        "revenue:sales",
        "refunds:customer",
        "fees:processing"
    };
}
