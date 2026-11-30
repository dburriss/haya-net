namespace Shop.Shipping.CarrierGateway;

/// <summary>Drops labels nobody can print any more and reports how many were removed.</summary>
public class LabelCleanupJob(LabelCache labels, CarrierOptions options)
{
    public async Task RunAsync(CancellationToken ct)
    {
        // Runs hourly. The label lifetime is days, so a coarse interval is plenty.
        var every = TimeSpan.FromHours(1);
        while (!ct.IsCancellationRequested)
        {
            var removed = labels.Evict();
            CarrierTelemetry.LabelsEvicted.Add(removed);
            if (options.Flags.StoreRawCarrierReplies) CarrierTelemetry.RawRepliesKept.Add(1);
            await Task.Delay(every, ct);
        }
    }
}

public class BookingRetryQueue
{
    private readonly Queue<(BookingRequest Request, int Attempts)> _queue = new();

    public int Pending => _queue.Count;

    public void Enqueue(BookingRequest request) => _queue.Enqueue((request, 0));

    public bool TryDequeue(out BookingRequest request, out int attempts)
    {
        var found = _queue.TryDequeue(out var item);
        request = item.Request;
        attempts = item.Attempts;
        return found;
    }

    public void Requeue(BookingRequest request, int attempts, int giveUpAfter)
    {
        if (attempts + 1 < giveUpAfter) _queue.Enqueue((request, attempts + 1));
    }
}
