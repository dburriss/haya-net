namespace Shop.Notifications.SmsGateway;

public interface ISmsEvent
{
    string RequestId { get; }
    DateTimeOffset At { get; }
}

public record SmsAccepted(string RequestId, string Sid, DateTimeOffset At) : ISmsEvent;

public record SmsHeld(string RequestId, DateTimeOffset NotBefore, DateTimeOffset At) : ISmsEvent;

public record SmsDropped(string RequestId, string Reason, DateTimeOffset At) : ISmsEvent;

public class SmsEventBuffer
{
    private readonly List<ISmsEvent> _events = new();

    public void Add(ISmsEvent smsEvent) => _events.Add(smsEvent);

    public IEnumerable<SmsHeld> Held() => _events.OfType<SmsHeld>();

    public int DroppedCount => _events.OfType<SmsDropped>().Count();
}
