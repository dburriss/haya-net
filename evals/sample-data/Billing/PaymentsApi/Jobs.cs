namespace Shop.Billing.PaymentsApi;

/// <summary>Background job: closes attempts that never got an outcome and prunes old rows.</summary>
public class AttemptSweeper(AttemptStore store, PaymentsOptions options, PaymentEventBuffer events)
{
    public DateTimeOffset? LastRun { get; private set; }

    public async Task<int> RunOnce(DateTimeOffset now)
    {
        var stale = await store.FindStale(now - TimeSpan.FromMinutes(options.AbandonAfterMinutes));
        foreach (var id in stale)
        {
            await store.Mark(id, AttemptState.Abandoned);
            events.Raise(new PaymentAbandonedEvent(id, now));
        }

        await store.PurgeOlderThan(now - TimeSpan.FromDays(options.AttemptRetentionDays));
        events.Flush();
        LastRun = now;
        return stale.Count;
    }

    public async Task Loop(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await RunOnce(DateTimeOffset.UtcNow);
            }
            catch (Exception)
            {
                // The next tick tries again; the health check reports a sweeper that stops running.
            }
            await Task.Delay(TimeSpan.FromMinutes(1), stop);
        }
    }
}
