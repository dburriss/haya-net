namespace Shop.Billing.InvoiceWorker;

/// <summary>Invoice numbers from before the year was part of the number.</summary>
public static class LegacyInvoiceNumbers
{
    [Obsolete("Numbers were INV-{sequence} until 2021. Parse only, never issue.")]
    public static string Issue(long sequence) => $"INV-{sequence:000000}";

    public static bool IsLegacy(string number) => number.StartsWith("INV-", StringComparison.Ordinal) && number.Count(c => c == '-') == 1;

    public static int? YearOf(string number)
    {
        var parts = number.Split('-');
        return parts.Length >= 3 && int.TryParse(parts[1], out var year) ? year : null;
    }
}
