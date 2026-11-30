using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Analytics.ReportingUi;

public sealed class ReportingMetrics : IDisposable
{
    private readonly Meter _meter = new("shop.analytics.reporting", "2.0.1");
    private readonly Counter<long> _renders;
    private readonly Counter<long> _cacheHits;
    private readonly Counter<long> _delayedTiles;
    private readonly Histogram<double> _tileSeconds;

    public ReportingMetrics()
    {
        _renders = _meter.CreateCounter<long>("reporting.dashboard.renders");
        _cacheHits = _meter.CreateCounter<long>("reporting.dashboard.cache_hits");
        _delayedTiles = _meter.CreateCounter<long>("reporting.tile.delayed");
        _tileSeconds = _meter.CreateHistogram<double>("reporting.tile.duration", "s");
    }

    public void Rendered(string dashboard) => _renders.Add(1, new KeyValuePair<string, object?>("dashboard", dashboard));

    public void CacheHit(string dashboard) => _cacheHits.Add(1, new KeyValuePair<string, object?>("dashboard", dashboard));

    public void Delayed(string dashboard) => _delayedTiles.Add(1, new KeyValuePair<string, object?>("dashboard", dashboard));

    public void TileTimed(TimeSpan elapsed) => _tileSeconds.Record(elapsed.TotalSeconds);

    public void Dispose() => _meter.Dispose();
}

public static class ReportingActivity
{
    public static readonly ActivitySource Source = new("Shop.Analytics.ReportingUi");
}
