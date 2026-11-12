using System.Diagnostics.Metrics;

namespace Shop.Warehouse.StockReservation;

public static class ReservationTelemetry
{
    public static readonly Meter Meter = new("Shop.Warehouse.StockReservation", "1.0");

    public static readonly Counter<long> Placed = Meter.CreateCounter<long>("reservations.placed");
    public static readonly Counter<long> Refused = Meter.CreateCounter<long>("reservations.refused");
    public static readonly Counter<long> Swept = Meter.CreateCounter<long>("reservations.swept");

    public static void Outcome(StockReservationReply reply)
    {
        if (reply.Reserved) Placed.Add(1);
        else Refused.Add(1, new KeyValuePair<string, object?>("short", reply.ShortSkus.Count));
    }
}
