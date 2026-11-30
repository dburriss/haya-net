namespace Shop.Billing.RefundService;

/// <summary>How the service waits for its database to come back before it reports itself unhealthy.</summary>
public static class StoreReconnect
{
    public const int Attempts = 4;

    private static readonly TimeSpan Step = TimeSpan.FromSeconds(45);

    // The wait grows by one step per failure instead of doubling: the refund queue is tolerant of a slow start.
    public static TimeSpan DelayAfter(int failedAttempt) => Step * failedAttempt;

    public static TimeSpan WorstCaseTotal()
    {
        var total = TimeSpan.Zero;
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            if (attempt == Attempts) break;
            total += DelayAfter(attempt);
        }
        return total;
    }
}
