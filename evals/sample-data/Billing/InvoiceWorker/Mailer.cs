namespace Shop.Billing.InvoiceWorker;

public class InvoiceMailer(EmailGatewayClient emailGateway)
{
    public Task Send(Invoice invoice) =>
        emailGateway.SendInvoice(new EmailGatewayRequest
        {
            Recipient = invoice.CustomerId,
            Template = "invoice",
            Subject = $"Your invoice {invoice.Number}",
            Body = InvoiceText.Render(invoice),
            IdempotencyKey = invoice.Number
        });
}

public static class InvoiceText
{
    public static string Render(Invoice invoice) =>
        $"""
        Invoice {invoice.Number}
        Date: {invoice.IssuedOn:yyyy-MM-dd}
        Total: {invoice.GrossCents / 100m:0.00} {invoice.Currency}
        Of which VAT ({InvoiceBuilder.VatPercent}%): {invoice.VatCents / 100m:0.00} {invoice.Currency}
        """;
}
