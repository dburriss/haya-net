using System.Diagnostics.Metrics;

namespace Shop.Billing.PaymentGateway;

public static class GatewayMetrics
{
    private static readonly Meter Meter = new("Shop.Billing.PaymentGateway");
    private static readonly Counter<long> Authorisations = Meter.CreateCounter<long>("gateway.authorisations");
    private static readonly Counter<long> Failovers = Meter.CreateCounter<long>("gateway.failovers");
    private static readonly Histogram<double> ProviderLatencyMs = Meter.CreateHistogram<double>("gateway.provider.latency", unit: "ms");

    public static void Authorised(string network, bool approved) =>
        Authorisations.Add(1, new KeyValuePair<string, object?>("network", network), new KeyValuePair<string, object?>("approved", approved));

    public static void FailedOver(string from, string to) =>
        Failovers.Add(1, new KeyValuePair<string, object?>("from", from), new KeyValuePair<string, object?>("to", to));

    public static void Latency(string network, TimeSpan elapsed) =>
        ProviderLatencyMs.Record(elapsed.TotalMilliseconds, new KeyValuePair<string, object?>("network", network));
}
