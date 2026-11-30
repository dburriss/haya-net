namespace Shop.Notifications.EmailGateway;

/// <summary>Keeps one sender address below the provider's throttling threshold.</summary>
public static class SendRateCap
{
    public const int PerMinute = 600;

    public static bool Allows(int sentInLastMinute) => sentInLastMinute < PerMinute;
}
