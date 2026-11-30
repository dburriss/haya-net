using Microsoft.Extensions.Logging;

namespace Shop.Catalog.ProductImporter;

/// <summary>Decides which feeds are due and runs them through a caller-supplied import step, retrying failures with a pause.</summary>
public class ImportScheduler(ScheduleOptions schedule, ImportOptions options, TimeProvider clock, ILogger<ImportScheduler> log)
{
    private readonly HashSet<string> _doneToday = new();
    private DateOnly _day;

    public async Task<IReadOnlyList<ImportReport>> RunDue(Func<string, Task<ImportReport>> import)
    {
        var now = clock.GetUtcNow();
        if (DateOnly.FromDateTime(now.UtcDateTime) != _day)
        {
            _day = DateOnly.FromDateTime(now.UtcDateTime);
            _doneToday.Clear();
        }
        if (TimeOnly.FromDateTime(now.UtcDateTime) < schedule.RunAt) return Array.Empty<ImportReport>();

        var reports = new List<ImportReport>();
        foreach (var feed in schedule.Feeds.Where(f => !_doneToday.Contains(f)))
        {
            var report = await WithRetries(feed, import);
            if (report is null) continue;
            _doneToday.Add(feed);
            reports.Add(report);
        }
        return reports;
    }

    private async Task<ImportReport?> WithRetries(string feed, Func<string, Task<ImportReport>> import)
    {
        for (var attempt = 1; attempt <= options.Retries; attempt++)
        {
            try
            {
                return await import(feed);
            }
            catch (IOException ex)
            {
                log.LogError(ex, "Import of {Feed} failed on attempt {Attempt}", feed, attempt);
                await Task.Delay(options.RetryPause);
            }
        }
        return null;
    }
}
