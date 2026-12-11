namespace Shipping.Domain;

public record Address(string Street, string City, string PostalCode, string Country);

public record Shipment(Guid Id, Guid OrderId, Address To, string Carrier, string Status);

public record Rate(string Carrier, decimal Price, int Days);
