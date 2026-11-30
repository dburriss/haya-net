namespace Shop.Notifications.EmailGateway;

public record MailHealth(bool Ok, string Text);

public class EmailHealthCheck(EmailEventSink events, ResendQueue queue)
{
    // Above this share of failed sends the provider is probably having an incident.
    private const double FailureAlarm = 0.2;

    public MailHealth Run()
    {
        var rate = events.FailureRate();
        if (rate > FailureAlarm) return new MailHealth(false, $"{rate:P0} of sends failed");
        if (queue.Count > 0) return new MailHealth(true, $"{queue.Count} parked for resend");
        return new MailHealth(true, "ok");
    }
}
