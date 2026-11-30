namespace Shop.Billing.LedgerService;

/// <summary>How the service waits for its database to come back before it reports itself unhealthy.</summary>
public static class StoreReconnect
{
    public const int Attempts = 5;

    private const int InitialMs = 200;
    private const int Factor = 3;
    private static readonly TimeSpan Cap = TimeSpan.FromSeconds(5);

    public static TimeSpan DelayAfter(int failedAttempt)
    {
        var ms = InitialMs * Math.Pow(Factor, failedAttempt - 1);
        return TimeSpan.FromMilliseconds(Math.Min(ms, Cap.TotalMilliseconds));
    }

    // The service waits between attempts only: nothing is left to wait for after the last one fails.
    public static TimeSpan WorstCaseTotal()
    {
        var total = TimeSpan.Zero;
        for (var attempt = 1; attempt < Attempts; attempt++)
            total += DelayAfter(attempt);
        return total;
    }
}
