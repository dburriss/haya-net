namespace Shop.Notifications.SmsGateway;

public record DeferredText(SmsGatewayRequest Request, DateTimeOffset NotBefore, DateTimeOffset QueuedAt);

/// <summary>Holds promotional texts that arrived during quiet hours and releases them when the hours end.</summary>
public class DeferredTextQueue(SmsOptions options, TimeProvider clock)
{
    private readonly List<DeferredText> _items = new();

    public int Count => _items.Count;

    public void Add(SmsGatewayRequest request, DateTimeOffset notBefore) =>
        _items.Add(new DeferredText(request, notBefore, clock.GetUtcNow()));

    public IReadOnlyList<DeferredText> TakeDue()
    {
        var now = clock.GetUtcNow();
        var due = _items.Where(i => i.NotBefore <= now).Take(options.Deferral.FlushBatchSize).ToList();
        foreach (var item in due) _items.Remove(item);
        return due;
    }

    // A promotion that could not go out in time is no longer relevant, so it is thrown away instead of sent late.
    public IReadOnlyList<DeferredText> DropExpired()
    {
        var cutoff = clock.GetUtcNow() - TimeSpan.FromHours(options.Deferral.ExpireAfterHours);
        var expired = _items.Where(i => i.QueuedAt < cutoff).ToList();
        foreach (var item in expired) _items.Remove(item);
        return expired;
    }
}

public class LedgerCleanupJob(SmsOptions options, TimeProvider clock)
{
    public int Run()
    {
        if (!Directory.Exists(options.Ledger.Directory)) return 0;

        var cutoff = clock.GetUtcNow().AddDays(-options.Ledger.KeepDays);
        var removed = 0;
        foreach (var file in Directory.EnumerateFiles(options.Ledger.Directory, "sms-*.jsonl"))
        {
            if (File.GetLastWriteTimeUtc(file) < cutoff.UtcDateTime)
            {
                File.Delete(file);
                removed++;
            }
        }

        return removed;
    }
}
