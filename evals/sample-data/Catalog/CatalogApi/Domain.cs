namespace Shop.Catalog.CatalogApi;

public record Product(
    string Id,
    string Sku,
    string Name,
    string Category,
    string Description,
    string Currency,
    IReadOnlyList<string> ImageIds);

public enum Availability
{
    InStock,
    LowStock,
    OutOfStock,
    Unconfirmed
}

public record ProductView(Product Product, decimal? Price, Availability Availability);

public record CategoryPage(string Category, int Page, int PageSize, IReadOnlyList<ProductView> Products);

public static class Paging
{
    public const int DefaultSize = 24;
    public const int Ceiling = 48;

    public static int Clamp(int? requested) =>
        requested is null or <= 0 ? DefaultSize : Math.Min(requested.Value, Ceiling);
}
