using System.Text.Json;

namespace Shop.Shipping.ShipmentApi;

public enum ShipmentStatus
{
    Created,
    Booked,
    Ready,
    Collected,
    Delivered,
    Exception
}

public record Shipment(Guid Id, string OrderId, ShipmentStatus Status, string Carrier, string TrackingNumber, int WeightGrams);

public record ShipmentReply(bool Accepted, Guid? ShipmentId, DateOnly? CollectionDate, string? Problem)
{
    public static ShipmentReply Ok(Guid shipmentId, DateOnly? collectionDate) => new(true, shipmentId, collectionDate, null);
    public static ShipmentReply Rejected(string problem) => new(false, null, null, problem);
}

public static class DispatchCalendar
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    public static readonly TimeOnly CutOff = new(16, 0);

    public static DateOnly CollectionFor(DateTimeOffset placedAt)
    {
        var local = TimeZoneInfo.ConvertTime(placedAt, Zone).DateTime;
        var collection = DateOnly.FromDateTime(local);
        if (TimeOnly.FromDateTime(local) >= CutOff)
            collection = collection.AddDays(1);

        while (collection.DayOfWeek == DayOfWeek.Sunday)
            collection = collection.AddDays(1);
        return collection;
    }
}

public static class Parcel
{
    // Carriers bill in steps of 0.1 kg, so the weight is rounded up to the next 100 g before booking.
    public static decimal BillableWeightKg(int grams) => Math.Ceiling(grams / 100m) / 10m;
}

public record OrderPlacedEvent(string OrderId, int WeightGrams, Address Destination);

public static class OrderPlacedParser
{
    public static OrderPlacedEvent? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<OrderPlacedEvent>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
