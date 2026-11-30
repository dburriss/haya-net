namespace Shop.Notifications.SmsGateway;

[Obsolete("Replaced by SegmentCounter, which understands unicode bodies.")]
public static class LegacyLength
{
    public static int Parts(string body) => (body.Length + 159) / 160;
}

public static class LegacyNumbers
{
    /// <summary>Numbers in old customer records start with 06 or 00; the gateway only sends to E.164.</summary>
    public static string ToE164(string national) => national switch
    {
        _ when national.StartsWith("06") => "+316" + national[2..],
        _ when national.StartsWith("00") => "+" + national[2..],
        _ => national
    };
}
