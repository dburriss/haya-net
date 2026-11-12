namespace Shop.Catalog.ProductImporter;

public static class ImporterExtensions
{
    public static decimal ToUnits(this long cents) => cents / 100m;

    public static double RejectedShare(this FeedBatch batch) =>
        batch.Rows.Count + batch.Rejected == 0 ? 0 : batch.Rejected / (double)(batch.Rows.Count + batch.Rejected);

    public static IEnumerable<FeedRow> InCategory(this IEnumerable<FeedRow> rows, string category) =>
        rows.Where(r => string.Equals(r.Category, category, StringComparison.OrdinalIgnoreCase));

    public static string Describe(this ImportReport report) =>
        report.Aborted
            ? $"{report.FeedId}: aborted ({report.Rejected} rejected)"
            : $"{report.FeedId}: {report.Applied} applied, {report.Held} held, {report.Rejected} rejected";
}
