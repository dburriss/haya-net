using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Billing.FraudModel;

public static class ModelMetrics
{
    private static readonly Meter Meter = new("Shop.Billing.FraudModel");
    private static readonly Counter<long> Predictions = Meter.CreateCounter<long>("model.predictions");
    private static readonly Histogram<double> LatencyMs = Meter.CreateHistogram<double>("model.latency", unit: "ms");

    public static T Time<T>(string version, Func<T> predict)
    {
        var watch = Stopwatch.StartNew();
        var result = predict();
        Predictions.Add(1, new KeyValuePair<string, object?>("version", version));
        LatencyMs.Record(watch.Elapsed.TotalMilliseconds);
        return result;
    }
}
