namespace Shop.Billing.InvoiceWorker;

/// <summary>Row in the accountants' monthly export.</summary>
public record InvoiceSnapshot(string Number, string OrderId, string Gross, string Vat, string Currency, string IssuedOn);

/// <summary>What the customer account page lists.</summary>
public record InvoiceSummary(string Number, string Total, DateTimeOffset IssuedOn);

/// <summary>Detail shown on the customer account page.</summary>
public record InvoiceView(string Number, string OrderId, string Net, string Vat, string Gross, string Currency);

public static class InvoiceMapper
{
    public static InvoiceSnapshot ToSnapshot(Invoice invoice) =>
        new(invoice.Number, invoice.OrderId, Major(invoice.GrossCents), Major(invoice.VatCents), invoice.Currency, invoice.IssuedOn.ToString("yyyy-MM-dd"));

    public static InvoiceSummary ToSummary(Invoice invoice) => new(invoice.Number, $"{Major(invoice.GrossCents)} {invoice.Currency}", invoice.IssuedOn);

    public static InvoiceView ToView(Invoice invoice) =>
        new(invoice.Number, invoice.OrderId, Major(invoice.GrossCents - invoice.VatCents), Major(invoice.VatCents), Major(invoice.GrossCents), invoice.Currency);

    private static string Major(long cents) => (cents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
