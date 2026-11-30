namespace Shop.Billing.PaymentGateway;

/// <summary>How the service waits for its database to come back before it reports itself unhealthy.</summary>
public static class StoreReconnect
{
    public const int Attempts = 6;

    private const int FirstDelaySeconds = 4;
    private const int MaxDelaySeconds = 30;

    public static TimeSpan DelayAfter(int failedAttempt)
    {
        var seconds = FirstDelaySeconds * (1 << (failedAttempt - 1));
        return TimeSpan.FromSeconds(Math.Min(seconds, MaxDelaySeconds));
    }

    public static TimeSpan WorstCaseTotal()
    {
        var total = TimeSpan.Zero;
        for (var attempt = 1; attempt <= Attempts - 1; attempt++)
            total += DelayAfter(attempt);
        return total;
    }
}
