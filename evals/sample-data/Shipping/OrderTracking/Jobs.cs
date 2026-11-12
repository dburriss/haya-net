namespace Shop.Shipping.OrderTracking;

/// <summary>Works through shipments that were booked but never polled, for instance after an outage.</summary>
public class PollBackfillJob(TrackingOptions options, TimeProvider clock)
{
    private readonly Queue<Guid> _waiting = new();

    public int Waiting => _waiting.Count;

    public void Add(IEnumerable<Guid> shipmentIds)
    {
        foreach (var id in shipmentIds) _waiting.Enqueue(id);
    }

    public IReadOnlyList<Guid> NextBatch()
    {
        if (!options.Backfill.Enabled) return [];

        var batch = new List<Guid>();
        while (batch.Count < options.Backfill.BatchSize && _waiting.TryDequeue(out var id))
            batch.Add(id);
        return batch;
    }

    public async Task RunAsync(Func<IReadOnlyList<Guid>, Task> handle, CancellationToken ct)
    {
        var pause = TimeSpan.FromSeconds(options.Backfill.PauseSeconds);
        while (!ct.IsCancellationRequested)
        {
            var batch = NextBatch();
            if (batch.Count > 0) await handle(batch);
            await Task.Delay(pause, ct);
        }
    }

    public DateTimeOffset StartedAt { get; } = clock.GetUtcNow();
}

public class DelayNoticePlanner(TrackingOptions options)
{
    public bool ShouldNotify(DateOnly estimated, DateOnly today, bool alreadyNotified) =>
        options.Flags.SendDelayNotices
        && !alreadyNotified
        && (today.ToDateTime(TimeOnly.MinValue) - estimated.ToDateTime(TimeOnly.MinValue)).TotalHours >= options.DelayNoticeAfterHours;
}
