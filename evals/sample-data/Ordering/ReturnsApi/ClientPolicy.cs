namespace Shop.Ordering.ReturnsApi;

/// <summary>Returns are processed in the background, so it is patient with OrderService.</summary>
public static class OrderServiceClientPolicy
{
    public const int MaxAttempts = 4;
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    public static bool ShouldRetry(int attemptsSoFar) => attemptsSoFar < MaxAttempts;
}
