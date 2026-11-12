namespace Shop.Analytics.ReportingUi;

public interface IReportingClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IDigestMailer
{
    Task Send(string recipient, string subject, string body, CancellationToken ct);
}

public sealed record DigestSubscription(string Recipient, string DashboardId, bool Active);

/// <summary>Decides when the morning digest e-mails go out.</summary>
public sealed class DigestSchedule(ReportingOptions options, IReportingClock clock)
{
    private DateOnly? _lastRun;

    public bool IsDue()
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        return options.Flags.ScheduledDigests && now.Hour >= options.DigestHourUtc && _lastRun != today;
    }

    public void MarkRun() => _lastRun = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
}

public sealed class DigestJob(DigestSchedule schedule, IDigestMailer mailer, Func<string, CancellationToken, Task<string>> renderText, IReportingClock clock)
{
    private const int MaxSendAttempts = 3;

    public async Task<int> RunIfDue(IEnumerable<DigestSubscription> subscriptions, CancellationToken ct)
    {
        if (!schedule.IsDue()) return 0;

        var sent = 0;
        foreach (var subscription in subscriptions.Where(s => s.Active))
        {
            var body = await renderText(subscription.DashboardId, ct);
            if (await TrySend(subscription, body, ct)) sent++;
        }

        schedule.MarkRun();
        return sent;
    }

    private async Task<bool> TrySend(DigestSubscription subscription, string body, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxSendAttempts; attempt++)
        {
            try
            {
                await mailer.Send(subscription.Recipient, $"Your digest for {clock.UtcNow:yyyy-MM-dd}", body, ct);
                return true;
            }
            catch (IOException) when (attempt < MaxSendAttempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt * 2), ct);
            }
            catch (IOException)
            {
                return false;
            }
        }

        return false;
    }
}
