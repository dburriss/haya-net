namespace Shop.Catalog.CatalogDb;

/// <summary>A few documents for local development databases.</summary>
public static class SeedData
{
    public static IReadOnlyList<ProductDocument> Products { get; } = new[]
    {
        new ProductDocument("TV-OLED-55", "55 inch OLED television", "tv-audio", "Lumen", 129_900, "EUR", null),
        new ProductDocument("PH-MOB-128", "Smartphone 128 GB", "phones", "Orbit", 49_900, "EUR", null),
        new ProductDocument("VAC-ROB-2", "Robot vacuum", "small-appliances", "Sweepy", 24_900, "EUR", null),
        new ProductDocument("TV-LCD-32", "32 inch LCD television", "tv-audio", "Lumen", 19_900, "EUR", DateTimeOffset.Parse("2024-01-31T00:00:00Z"))
    };
}

public static class Naming
{
    public static string IndexFor(string collection, params string[] fields) => $"ix_{collection}_{string.Join('_', fields)}";

    public static string UniqueIndexFor(string collection, params string[] fields) => $"ux_{collection}_{string.Join('_', fields)}";
}
