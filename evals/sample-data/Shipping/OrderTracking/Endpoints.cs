namespace Shop.Shipping.OrderTracking;

public record TrackingRequest(string OrderId, string PostalCode);

public record TrackingPage(string OrderId, string Status, string? LastScan, string? EstimatedDelivery, IReadOnlyList<TrackingEntry> Timeline);

/// <summary>Builds the pages for the customer tracking screen. The guard runs before anything about the parcel is revealed.</summary>
public class TrackingPageHandlers(
    TrackingAccessGuard guard, IScanHistory history, TrackingOptions options, TimeProvider clock)
{
    private static readonly TimeZoneInfo Amsterdam = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    public async Task<(int Status, object Body)> Page(
        TrackingRequest request, Shipment shipment, string deliveryPostalCode, CancellationToken ct = default)
    {
        try
        {
            guard.Verify(request.OrderId, request.PostalCode, deliveryPostalCode);
        }
        catch (TrackingLockedException ex)
        {
            TrackingTelemetry.LockedOut.Add(1);
            return (429, new { error = ex.Message, retryAt = ex.Until });
        }
        catch (PostalCodeMismatchException ex)
        {
            return (403, new { error = ex.Message });
        }

        var stored = await history.For(shipment.Id, options.HistoryLimit, ct);
        var scans = stored.Select(TrackingMapper.ToScan).ToList();
        var timeline = TrackingMapper.ToTimeline(shipment, scans, Amsterdam);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var reply = TrackingReply.From(shipment, today, isStale: false);
        TrackingTelemetry.Reply(reply);

        var last = options.Flags.ShowLastScanText ? reply.LastScan : null;
        return (200, new TrackingPage(reply.OrderId, reply.Status, last, reply.EstimatedDelivery?.ToString("yyyy-MM-dd"), timeline.Entries));
    }

    public IReadOnlyList<ScanRow> Fresh(IEnumerable<CarrierScan> scans, Guid shipmentId, DateTimeOffset since) =>
        scans.Since(since).Select(s => TrackingMapper.ToRow(shipmentId, s)).ToList();
}

public static class TrackingRoutes
{
    public const string ByOrder = "tracking/orders/{orderId}";
    public const string ByNumber = "tracking/parcels/{trackingNumber}";
    public const string Timeline = "tracking/orders/{orderId}/timeline";
}
