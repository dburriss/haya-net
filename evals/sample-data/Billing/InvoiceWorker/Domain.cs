namespace Shop.Billing.InvoiceWorker;

public record OrderPlaced(string OrderId, string CustomerId, long TotalCents, string Currency);

public record Invoice(string Number, string OrderId, string CustomerId, long GrossCents, long VatCents, string Currency, DateTimeOffset IssuedOn);
