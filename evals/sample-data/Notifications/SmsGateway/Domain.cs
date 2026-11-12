namespace Shop.Notifications.SmsGateway;

public sealed record SmsMessage(string To, string Body, SmsCategory Category)
{
    public static SmsMessage From(SmsGatewayRequest request) =>
        new(request.To, request.Body.Trim(), request.Category);
}

public static class QuietHours
{
    // Promotional texts are held between 21:00 and 08:00 on the recipient's own clock.
    private static readonly TimeOnly Start = new(21, 0);
    private static readonly TimeOnly End = new(8, 0);

    public static DateTimeOffset ToLocal(DateTimeOffset utc, string timeZone) =>
        TimeZoneInfo.ConvertTime(utc, TimeZoneInfo.FindSystemTimeZoneById(timeZone));

    public static bool Covers(DateTimeOffset local)
    {
        var time = TimeOnly.FromDateTime(local.DateTime);
        return time >= Start || time < End;
    }

    public static DateTimeOffset NextOpening(DateTimeOffset local)
    {
        var day = local.TimeOfDay < End.ToTimeSpan() ? local.Date : local.Date.AddDays(1);
        return new DateTimeOffset(day + End.ToTimeSpan(), local.Offset);
    }
}

// Allows at most maxMessages sends to one number within a rolling window.
public sealed class FrequencyCap(int maxMessages, TimeSpan window)
{
    private readonly Dictionary<string, Queue<DateTimeOffset>> _sent = new();

    public bool TryTake(string phone, DateTimeOffset now)
    {
        if (!_sent.TryGetValue(phone, out var times))
        {
            times = new Queue<DateTimeOffset>();
            _sent[phone] = times;
        }

        while (times.Count > 0 && now - times.Peek() > window)
            times.Dequeue();

        if (times.Count >= maxMessages)
            return false;

        times.Enqueue(now);
        return true;
    }
}
