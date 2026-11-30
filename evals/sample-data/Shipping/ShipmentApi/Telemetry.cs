using System.Diagnostics.Metrics;

namespace Shop.Shipping.ShipmentApi;

public static class ShipmentTelemetry
{
    public static readonly Meter Meter = new("Shop.Shipping.ShipmentApi", "1.0");

    public static readonly Counter<long> Created = Meter.CreateCounter<long>("shipments.created");
    public static readonly Counter<long> StuckFound = Meter.CreateCounter<long>("shipments.stuck");
    public static readonly Counter<long> SkippedEvents = Meter.CreateCounter<long>("shipments.events_skipped");

    public static void Transition(ShipmentStatus from, ShipmentStatus to) =>
        Meter.CreateCounter<long>("shipments.transitions").Add(1,
            new KeyValuePair<string, object?>("from", from.ToString()),
            new KeyValuePair<string, object?>("to", to.ToString()));
}
