using System.Text.Json;

namespace Shop.Ordering.BasketApi;

public class PricingServiceRequest
{
    public string Currency { get; init; } = "EUR";
    public List<string> Skus { get; init; } = new();
}

public class PricedItem
{
    public string Sku { get; init; } = "";
    public decimal Price { get; init; }
}

public class PricingServiceResponse
{
    public List<PricedItem> Items { get; init; } = new();
}

public class BasketCacheRequest
{
    public string BasketId { get; init; } = "";
    public string? Payload { get; init; }
}

public record BasketLineDto(string Sku, int Quantity, decimal UnitPrice, bool Stale);

public record BasketDto(string Id, string Currency, List<BasketLineDto> Lines);

public static class BasketMapper
{
    public static string ToJson(Basket basket) =>
        JsonSerializer.Serialize(new BasketDto(
            basket.Id,
            basket.Currency,
            basket.Lines.Select(l => new BasketLineDto(l.Sku, l.Quantity, l.UnitPrice.Amount, l.Stale)).ToList()));

    public static Basket FromJson(string json)
    {
        var dto = JsonSerializer.Deserialize<BasketDto>(json)
                  ?? throw new JsonException("Empty basket payload");
        var basket = new Basket(dto.Id, dto.Currency);
        foreach (var l in dto.Lines)
            basket.Put(new BasketLine(l.Sku, l.Quantity, new Money(l.UnitPrice, dto.Currency), l.Stale));
        return basket;
    }
}
