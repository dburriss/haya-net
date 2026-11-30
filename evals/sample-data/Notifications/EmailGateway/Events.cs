namespace Shop.Notifications.EmailGateway;

public interface IEmailEvent
{
    string RequestId { get; }
    DateTimeOffset At { get; }
}

public record EmailSent(string RequestId, string ProviderMessageId, DateTimeOffset At) : IEmailEvent;

public record EmailSuppressed(string RequestId, string Address, DateTimeOffset At) : IEmailEvent;

public record EmailFailed(string RequestId, string Reason, DateTimeOffset At) : IEmailEvent;

public class EmailEventSink
{
    private readonly List<IEmailEvent> _events = new();

    public void Add(IEmailEvent emailEvent) => _events.Add(emailEvent);

    public IReadOnlyList<IEmailEvent> Since(DateTimeOffset moment) => _events.Where(e => e.At >= moment).ToList();

    public double FailureRate()
    {
        var failed = _events.OfType<EmailFailed>().Count();
        return _events.Count == 0 ? 0 : (double)failed / _events.Count;
    }
}
