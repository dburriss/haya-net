namespace Shop.Ordering.CheckoutApi;

/// <summary>Checkout is on the customer's critical path, so it gives up on OrderService quickly.</summary>
public static class OrderServiceClientPolicy
{
    public const int MaxAttempts = 2;
    public static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(150);

    public static bool ShouldRetry(int attemptsSoFar) => attemptsSoFar < MaxAttempts;
}
