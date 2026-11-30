namespace Shop.Catalog.ProductImporter;

public record ImportRoute(string Verb, string Template, Func<string, Task<ImportReport>> Handle);

/// <summary>Operators can start an import for a feed by hand, for instance after the supplier re-sent a file.</summary>
public static class ImporterEndpoints
{
    public static IReadOnlyList<ImportRoute> Map(ProductImporter importer) => new[]
    {
        new ImportRoute("POST", "/imports/{feedId}", feedId => importer.Import(feedId))
    };
}
