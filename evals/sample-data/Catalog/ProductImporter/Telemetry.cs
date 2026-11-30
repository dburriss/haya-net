namespace Shop.Catalog.ProductImporter;

public static class ImportMetrics
{
    public const string RowsRead = "import.rows";
    public const string Applied = "import.applied";
    public const string Rejected = "import.rejected";
    public const string Held = "import.held";
    public const string Aborted = "import.aborted";
}

public class ImportCounters
{
    private readonly Dictionary<string, long> _values = new();

    public void Add(string name, long by = 1) => _values[name] = _values.GetValueOrDefault(name) + by;

    public long Get(string name) => _values.GetValueOrDefault(name);

    public void Record(ImportReport report)
    {
        Add(ImportMetrics.Applied, report.Applied);
        Add(ImportMetrics.Rejected, report.Rejected);
        Add(ImportMetrics.Held, report.Held);
        if (report.Aborted) Add(ImportMetrics.Aborted);
    }
}
