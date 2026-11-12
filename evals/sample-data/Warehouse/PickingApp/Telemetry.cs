using System.Diagnostics.Metrics;

namespace Shop.Warehouse.PickingApp;

public static class PickingTelemetry
{
    public static readonly Meter Meter = new("Shop.Warehouse.PickingApp", "1.0");

    public static readonly Counter<long> Scans = Meter.CreateCounter<long>("picking.scans");
    public static readonly Counter<long> Rejected = Meter.CreateCounter<long>("picking.rejected");
    public static readonly Counter<long> IdleClosed = Meter.CreateCounter<long>("picking.idle_closed");
    public static readonly Histogram<double> ListMinutes = Meter.CreateHistogram<double>("picking.list_minutes");

    public static void Result(PickResult result)
    {
        Scans.Add(1);
        if (result.Outcome is "rejected" or "held_for_review") Rejected.Add(1);
    }
}
