namespace Shop.Shipping.CarrierGateway;

public record BookingSummary(string OrderId, string Carrier, string TrackingNumber, string Weight);

public record BookingView(string OrderId, string Headline);

public record BookingSnapshot(BookingRequest Request, BookingReply Reply, DateTimeOffset At);

public static class BookingMapper
{
    public static BookingLogRow ToRow(BookingSnapshot snapshot) =>
        new(snapshot.Request.OrderId, snapshot.Reply.Carrier, snapshot.Reply.TrackingNumber, snapshot.Request.WeightKg, snapshot.At);

    public static BookingSummary ToSummary(BookingLogRow row) =>
        new(row.OrderId, row.Carrier.ToString().ToUpperInvariant(), row.TrackingNumber, $"{row.WeightKg:0.0} kg");

    public static BookingView ToView(BookingSummary summary) =>
        new(summary.OrderId, $"{summary.Carrier} {summary.TrackingNumber} ({summary.Weight})");

    public static DhlBooking ToDhl(BookingRequest request) =>
        new(request.OrderId, request.WeightKg, request.Destination);

    public static PostNLBooking ToPostNl(BookingRequest request) =>
        new(request.OrderId, request.WeightKg, request.Destination);
}
