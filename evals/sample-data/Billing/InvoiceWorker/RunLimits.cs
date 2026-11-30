namespace Shop.Billing.InvoiceWorker;

/// <summary>How many finished invoices one scheduled sweep hands over to the ledger.</summary>
public static class RunLimits
{
    public const int MaxPerRun = 250;

    public static IReadOnlyList<T> Slice<T>(IEnumerable<T> items) => items.Take(MaxPerRun).ToList();
}
