namespace Shop.Catalog.CatalogApi;

/// <summary>What a tile on a category page needs. Not the full product.</summary>
public record ProductCard(string Id, string Name, string ImageUrl, string? PriceLabel, string Badge);

/// <summary>What the product page needs, including the description.</summary>
public record ProductDetail(string Id, string Sku, string Name, string Description, string Category, string? PriceLabel, string Availability, IReadOnlyList<string> Images);

/// <summary>Flat copy used by the nightly export to the data platform.</summary>
public record ProductSnapshot(string Sku, string Name, string Category, decimal? Price, string Currency, DateTimeOffset TakenAt);

public record ProductSummary(string Id, string Name);

public class ProductMapper(HttpCachingOptions caching)
{
    private const string ImageHost = "https://img.shop.example";

    public ProductCard ToCard(ProductView view) => new(
        view.Product.Id,
        view.Product.Name,
        ImageUrl(view.Product, 480),
        PriceFormat.Label(view.Price, view.Product.Currency),
        BadgeFor(view.Availability));

    public ProductDetail ToDetail(ProductView view) => new(
        view.Product.Id,
        view.Product.Sku,
        view.Product.Name,
        view.Product.Description,
        view.Product.Category,
        PriceFormat.Label(view.Price, view.Product.Currency),
        view.Availability.ToString(),
        view.Product.ImageIds.Select(i => ImageUrl(i, 960)).ToList());

    public ProductSnapshot ToSnapshot(ProductView view, TimeProvider clock) =>
        new(view.Product.Sku, view.Product.Name, view.Product.Category, view.Price, view.Product.Currency, clock.GetUtcNow());

    public ProductSummary ToSummary(Product product) => new(product.Id, product.Name);

    public string CacheControl() =>
        $"{(caching.Private ? "private" : "public")}, max-age={caching.MaxAgeSeconds}, stale-while-revalidate={caching.StaleWhileRevalidateSeconds}";

    private static string ImageUrl(Product product, int width) =>
        product.ImageIds.Count == 0 ? $"{ImageHost}/placeholder/{width}.webp" : ImageUrl(product.ImageIds[0], width);

    private static string ImageUrl(string imageId, int width) => $"{ImageHost}/i/{imageId}?w={width}";

    private static string BadgeFor(Availability availability) => availability switch
    {
        Availability.LowStock => "Almost gone",
        Availability.OutOfStock => "Sold out",
        Availability.Unconfirmed => "",
        _ => ""
    };
}

public static class PriceFormat
{
    public static string? Label(decimal? price, string currency) => price switch
    {
        null => null,
        var p => currency switch
        {
            "EUR" => $"€ {p:0.00}",
            "GBP" => $"£{p:0.00}",
            _ => $"{p:0.00} {currency}"
        }
    };
}
