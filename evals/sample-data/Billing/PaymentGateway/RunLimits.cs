namespace Shop.Billing.PaymentGateway;

/// <summary>How many settled charges one scheduled sweep hands over to the ledger.</summary>
public static class RunLimits
{
    public const int MaxPerRun = 100;

    public static IReadOnlyList<T> Slice<T>(IEnumerable<T> items) => items.Take(MaxPerRun).ToList();
}
