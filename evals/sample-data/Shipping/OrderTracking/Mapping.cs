namespace Shop.Shipping.OrderTracking;

public record TrackingEntry(string When, string Text, ScanStage Stage);

public record TrackingTimeline(string OrderId, IReadOnlyList<TrackingEntry> Entries);

public record TrackingSnapshot(Guid ShipmentId, string Status, DateTimeOffset At);

public static class TrackingMapper
{
    public static CarrierScan ToScan(ScanRow row) => new(row.Code, row.At, row.Description);

    public static ScanRow ToRow(Guid shipmentId, CarrierScan scan) => new(shipmentId, scan.Code, scan.At, scan.Description);

    public static TrackingEntry ToEntry(CarrierScan scan, TimeZoneInfo zone)
    {
        var (stage, text) = ScanCodes.Decode(scan.Code);
        var local = TimeZoneInfo.ConvertTime(scan.At, zone);
        return new TrackingEntry(local.ToString("ddd d MMM HH:mm"), text, stage);
    }

    public static TrackingTimeline ToTimeline(Shipment shipment, IEnumerable<CarrierScan> scans, TimeZoneInfo zone) =>
        new(shipment.OrderId,
            ScanHistoryPolicy.Trim(ScanCodes.OnlyKnown(scans)).Select(s => ToEntry(s, zone)).ToList());

    public static TrackingSnapshot ToSnapshot(Shipment shipment, DateTimeOffset now) => new(shipment.Id, shipment.Status, now);
}
