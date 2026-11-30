namespace Shop.Storefront.MobileBff;

public record CatalogListRequest(string Category, int Page, int Size);

public class CatalogListReply
{
    public List<ProductDto> Items { get; init; } = new();
    public long Total { get; init; }
}

public record ProductDto(string Sku, string Name, string Description, long PriceCents, string Currency);

public record CheckoutRequest(string BasketId, string PaymentToken);

public class CheckoutReply
{
    public string? OrderId { get; init; }
    public string? Message { get; init; }
}

public record SignInRequest(string Email, string Password);

public record RefreshRequest(string RefreshToken);

public class SignInReply
{
    public string? AccessToken { get; init; }
    public string? RefreshToken { get; init; }
    public int ExpiresInSeconds { get; init; }
}

public class ParcelStatusReply
{
    public string Stage { get; init; } = "unknown";
    public string? EtaDate { get; init; }
}
