namespace Shop.Catalog.ProductImporter;

/// <summary>Reads the semicolon format of the 2018 supplier contract. One supplier still sends it on request.</summary>
public static class SemicolonFeed
{
    [Obsolete("Ask the supplier for the comma separated layout; see FeedParser.")]
    public static FeedBatch Parse(string text)
    {
        var rows = new List<FeedRow>();
        var rejected = 0;
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1))
        {
            var cells = line.Split(';');
            if (cells.Length != 5 || !long.TryParse(cells[3], out var cents))
            {
                rejected++;
                continue;
            }
            rows.Add(new FeedRow(SupplierSku.Normalize(cells[0]), cells[1], cells[2], cents, cells[4]));
        }
        return new FeedBatch(rows, rejected);
    }
}
