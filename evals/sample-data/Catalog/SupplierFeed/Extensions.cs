namespace Shop.Catalog.SupplierFeed;

public static class FeedExtensions
{
    public static string Megabytes(this int bytes) => $"{bytes / 1048576.0:0.0} MB";

    public static bool IsWeekend(this DateTimeOffset at) => at.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public static IEnumerable<Receipt> Refusals(this IEnumerable<Receipt> receipts) =>
        receipts.Where(r => r.Outcome == ReceiptOutcome.Refused);
}
