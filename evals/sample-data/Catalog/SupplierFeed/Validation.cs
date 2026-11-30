namespace Shop.Catalog.SupplierFeed;

public class ColumnLayout
{
    private static readonly string[] Expected = { "sku", "name", "category", "price", "currency" };

    public bool Matches(IReadOnlyList<string> columns) => columns.SequenceEqual(Expected);

    public IReadOnlyList<string> Missing(IReadOnlyList<string> columns) => Expected.Except(columns).ToList();
}

public class FileNameRules
{
    public bool Acceptable(string name) =>
        name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) && !name.Contains("..") && name.Length <= 120;
}
