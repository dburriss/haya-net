using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Ordering.OrderReadModel;

public enum ProjectorHealth
{
    Healthy,
    Lagging,
    Stalled
}

public record LagSample(long Committed, long HighWatermark, DateTimeOffset LastProgress);

/// <summary>The projector counts as unhealthy when it is far behind or has not moved for a while.</summary>
public class LagProbe(LagOptions options)
{
    public ProjectorHealth Evaluate(LagSample sample, DateTimeOffset now)
    {
        var lag = sample.HighWatermark - sample.Committed;
        var idle = now - sample.LastProgress;
        if (lag >= options.FailAtOffsets || (lag > 0 && idle > TimeSpan.FromSeconds(options.IdleFailSeconds))) return ProjectorHealth.Stalled;
        return lag >= options.WarnAtOffsets ? ProjectorHealth.Lagging : ProjectorHealth.Healthy;
    }
}

public static class ProjectorTelemetry
{
    public const string Name = "Shop.Ordering.ReadModel";
    public static readonly ActivitySource Source = new(Name);
    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> Projected = Meter.CreateCounter<long>("readmodel.projected");
    public static readonly Counter<long> Ignored = Meter.CreateCounter<long>("readmodel.ignored_events");
    public static readonly Counter<long> Parked = Meter.CreateCounter<long>("readmodel.parked_events");
    public static readonly Histogram<double> ProjectMs = Meter.CreateHistogram<double>("readmodel.project_ms");
}

public class ProjectionException(string message, string orderId) : Exception(message)
{
    public string OrderId { get; } = orderId;
}

public class MalformedEventException(string raw) : Exception("Event could not be parsed")
{
    public string Raw { get; } = raw.Length > 200 ? raw[..200] : raw;
}

/// <summary>Remembers failures per event so the runner can back off and eventually park the event.</summary>
public class FailureBook
{
    private readonly Dictionary<(string OrderId, long Offset), int> _failures = new();

    public int Record(string orderId, long offset)
    {
        var key = (orderId, offset);
        _failures[key] = _failures.GetValueOrDefault(key) + 1;
        return _failures[key];
    }

    public void Forget(string orderId, long offset) => _failures.Remove((orderId, offset));

    public int Pending => _failures.Count;
}

/// <summary>Where an event went when it could not be projected.</summary>
public record ParkedEvent(string OrderId, long Offset, string Reason, DateTimeOffset At, string Raw);

public class ParkingLot
{
    private readonly List<ParkedEvent> _items = new();

    public void Park(ParkedEvent item) => _items.Add(item);

    public IReadOnlyList<ParkedEvent> Items => _items;

    public IEnumerable<ParkedEvent> OlderThan(TimeSpan age, DateTimeOffset now) => _items.Where(i => now - i.At > age);
}

/// <summary>Tiny sliding window that tells how many events were projected recently.</summary>
public class ThroughputWindow(TimeSpan span)
{
    private readonly Queue<DateTimeOffset> _stamps = new();

    public void Mark(DateTimeOffset at)
    {
        _stamps.Enqueue(at);
        Trim(at);
    }

    public double PerSecond(DateTimeOffset now)
    {
        Trim(now);
        return _stamps.Count / span.TotalSeconds;
    }

    private void Trim(DateTimeOffset now)
    {
        while (_stamps.Count > 0 && now - _stamps.Peek() > span) _stamps.Dequeue();
    }
}
