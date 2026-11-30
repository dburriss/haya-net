namespace Shop.Notifications.EmailGateway;

/// <summary>Requests that the provider gave up on are parked here and offered again later.</summary>
public class ResendQueue(EmailOptions options, TimeProvider clock)
{
    private readonly List<(EmailGatewayRequest Request, DateTimeOffset RetryAt)> _parked = new();

    public int Count => _parked.Count;

    public bool Park(EmailGatewayRequest request)
    {
        if (_parked.Count >= options.Resend.QueueLimit) return false;

        _parked.Add((request, clock.GetUtcNow().AddMinutes(options.Resend.RetryAfterMinutes)));
        return true;
    }

    public IReadOnlyList<EmailGatewayRequest> TakeDue()
    {
        var now = clock.GetUtcNow();
        var due = _parked.Where(p => p.RetryAt <= now).ToList();
        _parked.RemoveAll(p => p.RetryAt <= now);
        return due.Select(d => d.Request).ToList();
    }
}

public class BounceIngestJob(BounceTracker tracker, EmailEventSink events, TimeProvider clock)
{
    public IReadOnlyList<string> Ingest(IEnumerable<string> feedLines)
    {
        var suppress = new List<string>();
        foreach (var line in feedLines.Where(l => l.Length > 0))
        {
            var bounce = BounceFeedParser.Parse(line);
            if (!tracker.ShouldSuppress(bounce)) continue;

            suppress.Add(bounce.Address);
            events.Add(new EmailSuppressed("bounce-feed", bounce.Address, clock.GetUtcNow()));
        }

        return suppress;
    }
}
