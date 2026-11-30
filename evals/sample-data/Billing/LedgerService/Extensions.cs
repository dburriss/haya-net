namespace Shop.Billing.LedgerService;

public static class LedgerExtensions
{
    public static bool IsBalanced(this LedgerEntry entry) => entry.Debits == entry.Credits;

    public static long Total(this LedgerEntry entry) => entry.Debits;

    public static IEnumerable<LedgerLine> OnAccount(this LedgerEntry entry, string account) =>
        entry.Lines.Where(l => l.Account == account);

    public static LedgerEntry Reversed(this LedgerEntry entry, string reference) =>
        new(reference, entry.OrderId, entry.Lines.Select(l => l with { Side = l.Side == Side.Debit ? Side.Credit : Side.Debit }).ToList());
}
