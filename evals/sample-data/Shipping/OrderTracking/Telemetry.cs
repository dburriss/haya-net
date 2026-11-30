using System.Diagnostics.Metrics;

namespace Shop.Shipping.OrderTracking;

public static class TrackingTelemetry
{
    public static readonly Meter Meter = new("Shop.Shipping.OrderTracking", "1.0");

    public static readonly Counter<long> Lookups = Meter.CreateCounter<long>("tracking.lookups");
    public static readonly Counter<long> StaleReplies = Meter.CreateCounter<long>("tracking.stale_replies");
    public static readonly Counter<long> LockedOut = Meter.CreateCounter<long>("tracking.locked_out");

    public static void Reply(TrackingReply reply)
    {
        Lookups.Add(1);
        if (reply.IsStale) StaleReplies.Add(1);
    }
}
