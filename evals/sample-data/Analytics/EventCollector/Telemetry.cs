using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Analytics.EventCollector;

/// <summary>Counters and timings for the collection loop, exported through the OpenTelemetry meter listener.</summary>
public sealed class CollectorMetrics : IDisposable
{
    public const string MeterName = "shop.analytics.collector";

    private readonly Meter _meter = new(MeterName, "1.2.0");
    private readonly Counter<long> _written;
    private readonly Counter<long> _parked;
    private readonly Counter<long> _duplicates;
    private readonly Histogram<double> _cycleSeconds;

    public CollectorMetrics()
    {
        _written = _meter.CreateCounter<long>("collector.events.written", "events", "Rows inserted into the warehouse");
        _parked = _meter.CreateCounter<long>("collector.events.parked", "events", "Messages sent to the dead letters");
        _duplicates = _meter.CreateCounter<long>("collector.events.duplicates", "events", "Messages skipped as already seen");
        _cycleSeconds = _meter.CreateHistogram<double>("collector.cycle.duration", "s", "Wall time of one cycle");
    }

    public void Written(int count, string source) => _written.Add(count, new KeyValuePair<string, object?>("source", source));

    public void Parked(int count, string topic) => _parked.Add(count, new KeyValuePair<string, object?>("topic", topic));

    public void Duplicate(string source) => _duplicates.Add(1, new KeyValuePair<string, object?>("source", source));

    public void CycleFinished(TimeSpan elapsed) => _cycleSeconds.Record(elapsed.TotalSeconds);

    public void Dispose() => _meter.Dispose();
}

public static class CollectorActivity
{
    public static readonly ActivitySource Source = new("Shop.Analytics.EventCollector");

    public static Activity? StartCycle(string consumerGroup)
    {
        var activity = Source.StartActivity("collect-cycle");
        activity?.SetTag("messaging.kafka.consumer.group", consumerGroup);
        return activity;
    }
}

/// <summary>Measures a block and reports it to the metrics when disposed.</summary>
public readonly struct CycleTimer(CollectorMetrics metrics) : IDisposable
{
    private readonly long _started = Stopwatch.GetTimestamp();

    public void Dispose() => metrics.CycleFinished(Stopwatch.GetElapsedTime(_started));
}
