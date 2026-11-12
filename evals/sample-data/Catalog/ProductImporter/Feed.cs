using System.Globalization;

namespace Shop.Catalog.ProductImporter;

public record FeedRow(string Sku, string Name, string Category, long PriceCents, string Currency);

public record FeedBatch(IReadOnlyList<FeedRow> Rows, int Rejected)
{
    // Up to one row in twenty may be junk. More than that means the supplier changed the layout, not that rows are bad.
    private const double Slack = 0.05;

    public bool WithinTolerance => Rows.Count + Rejected > 0 && Rejected <= (Rows.Count + Rejected) * Slack;
}

public static class FeedParser
{
    public static FeedBatch Parse(string csv)
    {
        var rows = new List<FeedRow>();
        var rejected = 0;
        foreach (var line in csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1))
        {
            var row = ParseLine(line);
            if (row is null) rejected++;
            else rows.Add(row);
        }
        return new FeedBatch(rows, rejected);
    }

    private static FeedRow? ParseLine(string line)
    {
        var cells = line.Split(',');
        if (cells.Length != 5) return null;
        if (!decimal.TryParse(cells[3], NumberStyles.Number, CultureInfo.InvariantCulture, out var price) || price <= 0) return null;
        if (string.IsNullOrWhiteSpace(cells[0]) || string.IsNullOrWhiteSpace(cells[1])) return null;

        return new FeedRow(SupplierSku.Normalize(cells[0]), cells[1].Trim(), cells[2].Trim(), (long)Math.Round(price * 100m), cells[4].Trim());
    }
}

public static class SupplierSku
{
    // Supplier codes can collide with our own sku space, so every imported code carries the supplier prefix.
    public static string Normalize(string raw)
    {
        var code = raw.Trim().ToUpperInvariant();
        return code.StartsWith("SUP-") ? code : $"SUP-{code}";
    }
}
