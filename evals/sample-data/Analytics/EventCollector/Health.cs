namespace Shop.Analytics.EventCollector;

public enum HealthLevel
{
    Healthy,
    Degraded,
    Unhealthy
}

public sealed record HealthReport(string Name, HealthLevel Level, string Detail);

public interface IHealthProbe
{
    string Name { get; }

    HealthReport Check();
}

/// <summary>Unhealthy when no cycle has finished recently.</summary>
public sealed class CycleFreshnessProbe(IClock clock, Func<DateTimeOffset?> lastCycle) : IHealthProbe
{
    public string Name => "cycle-freshness";

    public HealthReport Check()
    {
        var last = lastCycle();
        if (last is null) return new HealthReport(Name, HealthLevel.Degraded, "no cycle yet");

        var age = clock.UtcNow - last.Value;
        if (age > TimeSpan.FromMinutes(10)) return new HealthReport(Name, HealthLevel.Unhealthy, $"last cycle {age.TotalMinutes:0} minutes ago");
        if (age > TimeSpan.FromMinutes(3)) return new HealthReport(Name, HealthLevel.Degraded, $"last cycle {age.TotalMinutes:0} minutes ago");
        return new HealthReport(Name, HealthLevel.Healthy, "ok");
    }
}

public sealed class FailureStreakProbe(Func<int> failures) : IHealthProbe
{
    public string Name => "failure-streak";

    public HealthReport Check() => failures() switch
    {
        0 => new HealthReport(Name, HealthLevel.Healthy, "ok"),
        < 5 => new HealthReport(Name, HealthLevel.Degraded, $"{failures()} failed cycles in a row"),
        _ => new HealthReport(Name, HealthLevel.Unhealthy, $"{failures()} failed cycles in a row")
    };
}

public static class HealthAggregator
{
    public static HealthLevel Worst(IEnumerable<HealthReport> reports) =>
        reports.Select(r => r.Level).DefaultIfEmpty(HealthLevel.Healthy).Max();

    public static IReadOnlyList<HealthReport> RunAll(IEnumerable<IHealthProbe> probes) => probes.Select(p => p.Check()).ToList();
}
