namespace Shop.Billing.FraudModel;

/// <summary>How the service waits for its database to come back before it reports itself unhealthy.</summary>
public static class StoreReconnect
{
    public const int Attempts = 7;

    public static TimeSpan DelayAfter(int failedAttempt) => TimeSpan.FromSeconds(Math.Pow(2, failedAttempt - 1));

    // Prediction rows are not dropped quietly: after the final failed attempt the service still waits out
    // that attempt's delay once more, so a late recovery is noticed before the health check flips.
    public static TimeSpan WorstCaseTotal()
    {
        var total = TimeSpan.Zero;
        for (var attempt = 1; attempt <= Attempts; attempt++)
            total += DelayAfter(attempt);
        return total;
    }
}
