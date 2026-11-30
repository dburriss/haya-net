using System.Text.Json;

namespace Shop.Billing.InvoiceWorker;

public static class InvoiceBuilder
{
    // Shop prices already include VAT.
    public const decimal VatPercent = 21m;

    public static Invoice Build(OrderPlaced order, DateTimeOffset now)
    {
        var vat = (long)Math.Round(order.TotalCents * VatPercent / (100m + VatPercent), 0, MidpointRounding.ToEven);
        return new Invoice($"INV-{now.Year}-{order.OrderId.ToUpperInvariant()}", order.OrderId, order.CustomerId, order.TotalCents, vat, order.Currency, now);
    }
}

public static class PaymentTotals
{
    /// <summary>What has been booked as received for an order: credits on the receivables account from captures.</summary>
    public static long CapturedCents(IEnumerable<LedgerLineDto> lines) =>
        lines.Where(l => l.Reference.StartsWith("capture:", StringComparison.Ordinal) && l.Account == "receivable:orders" && l.Side == "C")
             .Sum(l => l.AmountCents);
}

public static class OrderPlacedParser
{
    public static OrderPlaced? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("Type", out var type) || type.GetString() != "OrderPlaced") return null;
        if (!root.TryGetProperty("OrderId", out var id) || !root.TryGetProperty("Body", out var bodyText)) return null;

        using var body = JsonDocument.Parse(bodyText.GetString() ?? "{}");
        var customer = body.RootElement.TryGetProperty("CustomerId", out var c) ? c.GetString() ?? "" : "";
        var currency = body.RootElement.TryGetProperty("Currency", out var cur) ? cur.GetString() ?? "EUR" : "EUR";
        var total = body.RootElement.TryGetProperty("Total", out var t) ? t.GetDecimal() : 0m;

        return new OrderPlaced(id.GetString()!, customer, (long)Math.Round(total * 100m, MidpointRounding.AwayFromZero), currency);
    }
}
