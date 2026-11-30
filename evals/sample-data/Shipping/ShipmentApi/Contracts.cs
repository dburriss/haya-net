namespace Shop.Shipping.ShipmentApi;

public record Address(string CountryCode, string PostalCode, string City, string Street);

/// <summary>Body of POST shipments, sent by the storefront.</summary>
public record CreateShipmentRequest(string OrderId, int WeightGrams, Address Destination);

public record PickedLine(string Sku, int Quantity);

/// <summary>Body of POST shipments/picked, sent by the warehouse picking app.</summary>
public record PickedConfirmation(string OrderId, IReadOnlyList<PickedLine> Lines, string PickedBy);

public record CarrierBookingRequest(string OrderId, decimal WeightKg, Address Destination);

public class CarrierBookingReply
{
    public string Carrier { get; init; } = "";
    public string TrackingNumber { get; init; } = "";
}
