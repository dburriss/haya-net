namespace Shop.Billing.LedgerService;

public enum AccountKind
{
    Asset,
    Liability,
    Revenue,
    Expense
}

public static class AccountClassifier
{
    public static AccountKind KindOf(string account) => account.Split(':')[0] switch
    {
        "clearing" or "receivable" => AccountKind.Asset,
        "refunds" => AccountKind.Liability,
        "revenue" => AccountKind.Revenue,
        "fees" => AccountKind.Expense,
        _ => AccountKind.Asset
    };

    /// <summary>Assets and expenses grow with debits; liabilities and revenue grow with credits.</summary>
    public static Side NormalSide(AccountKind kind) => kind is AccountKind.Asset or AccountKind.Expense ? Side.Debit : Side.Credit;

    public static long Signed(string account, Side side, long amountCents) =>
        side == NormalSide(KindOf(account)) ? amountCents : -amountCents;
}

public record AccountBalance(string Account, long BalanceCents);

public static class TrialBalance
{
    public static IReadOnlyList<AccountBalance> From(IEnumerable<LedgerRow> rows) =>
        rows.GroupBy(r => r.Account)
            .Select(g => new AccountBalance(g.Key, g.Sum(r => AccountClassifier.Signed(r.Account, r.Side, r.AmountCents))))
            .OrderBy(b => b.Account, StringComparer.Ordinal)
            .ToList();
}
