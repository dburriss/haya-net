namespace Shop.Shipping.CarrierGateway;

public record Address(string CountryCode, string PostalCode, string City, string Street);

/// <summary>Body of POST bookings, sent by the shipment service.</summary>
public record BookingRequest(string OrderId, decimal WeightKg, Address Destination);

public record BookingReply(Carrier Carrier, string TrackingNumber, string LabelUrl);

public record DhlBooking(string OrderReference, decimal WeightKg, Address Destination);

public class DhlReply
{
    public string TrackingNumber { get; init; } = "";
    public string LabelUrl { get; init; } = "";
}

public record PostNLBooking(string OrderReference, decimal WeightKg, Address Destination);

public class PostNLReply
{
    public string Barcode { get; init; } = "";
    public string LabelUrl { get; init; } = "";
}
