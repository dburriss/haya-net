namespace Shop.Billing.RefundService;

/// <summary>How many paid-out refunds one scheduled sweep hands over to the ledger.</summary>
public static class RunLimits
{
    public const int MaxPerRun = 50;

    public static IReadOnlyList<T> Slice<T>(IEnumerable<T> items) => items.Take(MaxPerRun).ToList();
}
