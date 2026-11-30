namespace Shop.Storefront.WebShop;

public static class ProductMapper
{
    public static IReadOnlyList<ProductCard> ToCards(IEnumerable<ProductDto> products) => products.Select(ProductCard.From).ToList();

    public static ProductTile ToTile(ProductDto product, bool onSale) =>
        new(product.Sku, product.Name.Truncate(60), Money.Format(product.PriceCents, product.Currency), onSale, product.StockOnHand switch
        {
            <= 0 => StockBadge.SoldOut,
            <= 3 => StockBadge.LastFew,
            _ => StockBadge.InStock
        });
}

public enum StockBadge { InStock, LastFew, SoldOut }

public record ProductTile(string Sku, string Title, string Price, bool OnSale, StockBadge Badge);

public static class BasketMapper
{
    public static MiniBasket ToMini(BasketSummary summary) =>
        new(summary.BasketId, summary.Lines.Sum(l => l.Quantity), Money.Format(summary.TotalCents, summary.Currency));

    public static IEnumerable<BasketLineDto> OnlyFresh(BasketSummary summary) => summary.Lines.Where(l => !l.Stale);
}

public record MiniBasket(string BasketId, int ItemCount, string Total);
