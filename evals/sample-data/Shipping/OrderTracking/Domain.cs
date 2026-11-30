namespace Shop.Shipping.OrderTracking;

public record Shipment(
    Guid Id,
    string OrderId,
    string Status,
    string TrackingNumber,
    DateTimeOffset? PolledAt,
    string? LastScan);

public static class TrackingPolicy
{
    public static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(15);

    public static bool PollDue(DateTimeOffset? polledAt, DateTimeOffset now) =>
        polledAt is null || now - polledAt.Value >= PollEvery;

    public static string StatusFor(string? scanCode) => scanCode switch
    {
        "DLVR" => "Delivered",
        "OFD" => "Out for delivery",
        "EXC" => "Exception",
        null => "Booked",
        _ => "In transit"
    };
}

public static class DeliveryEstimate
{
    public const int DeliveryDays = 2;

    // Parcels are delivered Monday to Saturday. Sundays are skipped when counting the days.
    public static DateOnly EarliestFrom(DateOnly shippedOn)
    {
        var date = shippedOn;
        var counted = 0;
        while (counted < DeliveryDays)
        {
            date = date.AddDays(1);
            if (date.DayOfWeek != DayOfWeek.Sunday) counted++;
        }
        return date;
    }
}

public record TrackingReply(string OrderId, string Status, string? LastScan, DateOnly? EstimatedDelivery, bool IsStale)
{
    public static TrackingReply NotFound(string orderId) => new(orderId, "Unknown", null, null, false);

    public static TrackingReply From(Shipment shipment, DateOnly today, bool isStale) =>
        new(shipment.OrderId, shipment.Status, shipment.LastScan,
            shipment.Status == "Delivered" ? null : DeliveryEstimate.EarliestFrom(today), isStale);
}
