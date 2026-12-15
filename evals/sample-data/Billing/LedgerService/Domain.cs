namespace Shop.Billing.LedgerService;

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
