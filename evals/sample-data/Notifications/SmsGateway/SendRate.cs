namespace Shop.Notifications.SmsGateway;

/// <summary>Keeps one sender number below the carrier's throttling threshold.</summary>
public static class SendRateCap
{
    public const int PerMinute = 120;

    public static bool Allows(int sentInLastMinute) => sentInLastMinute < PerMinute;
}
