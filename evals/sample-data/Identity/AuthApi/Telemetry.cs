using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Identity.AuthApi;

public static class AuthTelemetry
{
    public const string SourceName = "Shop.Identity.AuthApi";
    public static readonly ActivitySource Source = new(SourceName);
    public static readonly Meter Meter = new(SourceName, "1.0");

    public static readonly Counter<long> SignIns = Meter.CreateCounter<long>("auth.sign_ins");
    public static readonly Counter<long> Failures = Meter.CreateCounter<long>("auth.sign_in_failures");
    public static readonly Histogram<double> HashSeconds = Meter.CreateHistogram<double>("auth.password_hash_seconds");

    public static void RecordOutcome(bool succeeded, string reason)
    {
        if (succeeded) SignIns.Add(1);
        else Failures.Add(1, new KeyValuePair<string, object?>("reason", reason));
    }
}

public class TimedHasher(PasswordHasher inner)
{
    public bool Verify(string password, string stored)
    {
        var started = Stopwatch.GetTimestamp();
        var ok = inner.Verify(password, stored);
        AuthTelemetry.HashSeconds.Record(Stopwatch.GetElapsedTime(started).TotalSeconds);
        return ok;
    }
}

public enum HealthState
{
    Healthy,
    Degraded,
    Unhealthy,
}

public record HealthReport(string Name, HealthState State, string Detail);

public interface IHealthProbe
{
    string Name { get; }
    Task<HealthReport> Check();
}

public class EventBufferProbe(RecentEventBuffer buffer) : IHealthProbe
{
    public string Name => "event-buffer";

    public Task<HealthReport> Check()
    {
        var failures = buffer.CountOf("identity.sign_in_failed");
        var total = Math.Max(1, buffer.Snapshot().Count);
        var state = failures * 2 > total ? HealthState.Degraded : HealthState.Healthy;
        return Task.FromResult(new HealthReport(Name, state, $"{failures} of {total} recent events were failures"));
    }
}

public class SigningKeyProbe(Func<DateTimeOffset> clock, DateTimeOffset rotatedAt) : IHealthProbe
{
    private static readonly TimeSpan MaxKeyAge = TimeSpan.FromDays(90);

    public string Name => "signing-key";

    public Task<HealthReport> Check()
    {
        var age = clock() - rotatedAt;
        var state = age > MaxKeyAge ? HealthState.Unhealthy : HealthState.Healthy;
        return Task.FromResult(new HealthReport(Name, state, $"key is {age.Days} days old"));
    }
}

public static class HealthAggregator
{
    public static async Task<HealthState> Worst(IEnumerable<IHealthProbe> probes)
    {
        var worst = HealthState.Healthy;
        foreach (var probe in probes)
        {
            var report = await probe.Check();
            if (report.State > worst) worst = report.State;
        }
        return worst;
    }
}
