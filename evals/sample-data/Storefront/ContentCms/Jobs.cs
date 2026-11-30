namespace Shop.Storefront.ContentCms;

public interface IDraftStore
{
    Task<IReadOnlyList<PageDraft>> UntouchedSince(DateTimeOffset cutoff);
    Task Delete(string slug, string locale);
}

/// <summary>Removes drafts nobody has touched for a while. Published pages are never candidates.</summary>
public class DraftPurgeJob(IDraftStore store, ContentCmsOptions options)
{
    public async Task<int> Run(DateTimeOffset now)
    {
        var cutoff = now.AddDays(-options.Retention.DraftDays);
        var stale = await store.UntouchedSince(cutoff);
        var purged = 0;
        foreach (var draft in stale.Where(d => d.State is PageState.Draft or PageState.Archived))
        {
            await store.Delete(draft.Slug, draft.Locale);
            purged++;
        }
        return purged;
    }
}

public class BannerExpiryJob(Func<DateTimeOffset, Task<IReadOnlyList<Banner>>> findEnded, Func<string, Task> hide)
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    public async Task<int> Sweep(DateTimeOffset now)
    {
        var ended = await findEnded(now);
        foreach (var banner in ended) await hide(banner.Id);
        return ended.Count;
    }

    public async Task Loop(Func<DateTimeOffset> clock, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Every);
        while (await timer.WaitForNextTickAsync(ct)) await Sweep(clock());
    }
}

public class OutboxRelay(Func<IReadOnlyList<ContentEvent>, Task> publish)
{
    private const int BatchSize = 50;
    private readonly Queue<ContentEvent> _outbox = new();

    public void Add(ContentEvent evt) => _outbox.Enqueue(evt);

    public async Task<int> Relay()
    {
        var batch = new List<ContentEvent>();
        while (batch.Count < BatchSize && _outbox.TryDequeue(out var evt)) batch.Add(evt);
        if (batch.Count > 0) await publish(batch);
        return batch.Count;
    }
}
