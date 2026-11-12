namespace Shop.Analytics.EventCollector;

/// <summary>Builds the small JSON document served on the worker's /status endpoint.</summary>
public sealed class StatusReporter(IClock clock, IEnumerable<IHealthProbe> probes)
{
    private readonly DateTimeOffset _startedAt = clock.UtcNow;

    public StatusDocument Build(int written, int parked)
    {
        var reports = HealthAggregator.RunAll(probes);
        return new StatusDocument(
            Level: HealthAggregator.Worst(reports).ToString().ToLowerInvariant(),
            UptimeMinutes: (int)(clock.UtcNow - _startedAt).TotalMinutes,
            Written: written,
            Parked: parked,
            Probes: reports);
    }
}

public sealed record StatusDocument(string Level, int UptimeMinutes, int Written, int Parked, IReadOnlyList<HealthReport> Probes);
