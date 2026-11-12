namespace Shop.Storefront.WebShop;

public record CatalogListRequest(string Category, int Page, int Size);

public class CatalogListReply
{
    public List<ProductDto> Items { get; init; } = new();
    public long Total { get; init; }
}

public record ProductDto(string Sku, string Name, long PriceCents, string Currency, int StockOnHand);

public record BasketAddRequest(string BasketId, string Sku, int Quantity);

public class BasketSummary
{
    public string BasketId { get; init; } = "";
    public string Currency { get; init; } = "EUR";
    public long TotalCents { get; init; }
    public List<BasketLineDto> Lines { get; init; } = new();
}

public record BasketLineDto(string Sku, int Quantity, bool Stale);

public record SignInRequest(string Email, string Password)
{
    public static string NormaliseEmail(string email) => email.Trim().ToLowerInvariant();
}

public class SignInReply
{
    public bool Succeeded { get; init; }
    public string? AccessToken { get; init; }
    public string? Message { get; init; }
}

public record CheckoutRequest(string BasketId, string PaymentToken);

public class CheckoutReply
{
    public string? OrderId { get; init; }
    public string? Message { get; init; }
}
