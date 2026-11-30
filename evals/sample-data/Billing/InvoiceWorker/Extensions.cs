namespace Shop.Billing.InvoiceWorker;

public static class InvoiceExtensions
{
    public static long NetCents(this Invoice invoice) => invoice.GrossCents - invoice.VatCents;

    public static bool IsFromYear(this Invoice invoice, int year) => invoice.IssuedOn.Year == year;

    public static IEnumerable<Invoice> InMonth(this IEnumerable<Invoice> invoices, int year, int month) =>
        invoices.Where(i => i.IssuedOn.Year == year && i.IssuedOn.Month == month);

    public static long TotalGross(this IEnumerable<Invoice> invoices) => invoices.Sum(i => i.GrossCents);
}
