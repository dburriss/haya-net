namespace Shop.Shipping.OrderTracking;

public interface ITrackingEvent
{
    Guid ShipmentId { get; }
    DateTimeOffset At { get; }
}

public record ScanReceived(Guid ShipmentId, string Code, DateTimeOffset At) : ITrackingEvent;

public record ParcelDelayed(Guid ShipmentId, TimeSpan Late, DateTimeOffset At) : ITrackingEvent;

public record ParcelDelivered(Guid ShipmentId, DateTimeOffset At) : ITrackingEvent;

public static class TrackingEvents
{
    public static IEnumerable<ITrackingEvent> From(Guid shipmentId, IEnumerable<CarrierScan> newScans)
    {
        foreach (var scan in newScans.OrderBy(s => s.At))
        {
            yield return new ScanReceived(shipmentId, scan.Code, scan.At);
            if (scan.Code == "DLVR") yield return new ParcelDelivered(shipmentId, scan.At);
        }
    }
}
