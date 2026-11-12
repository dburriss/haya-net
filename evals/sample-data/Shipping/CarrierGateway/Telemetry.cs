using System.Diagnostics.Metrics;

namespace Shop.Shipping.CarrierGateway;

public static class CarrierTelemetry
{
    public static readonly Meter Meter = new("Shop.Shipping.CarrierGateway", "1.0");

    public static readonly Counter<long> Booked = Meter.CreateCounter<long>("carrier.booked");
    public static readonly Counter<long> Fallbacks = Meter.CreateCounter<long>("carrier.fallbacks");
    public static readonly Counter<long> LabelsEvicted = Meter.CreateCounter<long>("carrier.labels_evicted");
    public static readonly Counter<long> RawRepliesKept = Meter.CreateCounter<long>("carrier.raw_replies_kept");

    public static void Booking(BookingReply reply) =>
        Booked.Add(1, new KeyValuePair<string, object?>("carrier", reply.Carrier.ToString()));
}
