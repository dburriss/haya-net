namespace Shop.Ordering.BasketApi;

/// <summary>Version 1 of the basket payload. Prices were bare decimals and the currency was implied.</summary>
[Obsolete("Use BasketResponseV2. V1 is served only to the 2022 mobile app builds.")]
public record BasketResponseV1(string Id, List<BasketLineV1> Lines, decimal Total);

[Obsolete("Use BasketLineResponseV2.")]
public record BasketLineV1(string Sku, int Qty, decimal Price);

public record BasketResponseV2(string Id, string Currency, List<BasketLineResponseV2> Lines, MoneyDto Total, bool PricesStale, DateTimeOffset UpdatedAt);

public record BasketLineResponseV2(string Sku, int Quantity, MoneyDto UnitPrice, MoneyDto LineTotal, bool Stale);

public record MoneyDto(decimal Amount, string Currency);

public static class ContractMapperV2
{
    public static MoneyDto ToDto(Money money) => new(money.Amount, money.Currency);

    public static BasketResponseV2 ToResponse(Basket basket) =>
        new(basket.Id, basket.Currency,
            basket.Lines.Select(l => new BasketLineResponseV2(l.Sku, l.Quantity, ToDto(l.UnitPrice), ToDto(l.LineTotal), l.Stale)).ToList(),
            ToDto(basket.Total()),
            basket.Lines.Any(l => l.Stale),
            basket.UpdatedAt);

#pragma warning disable CS0618
    public static BasketResponseV1 ToV1(Basket basket) =>
        new(basket.Id, basket.Lines.Select(l => new BasketLineV1(l.Sku, l.Quantity, l.UnitPrice.Amount)).ToList(), basket.Total().Amount);
#pragma warning restore CS0618
}

public record AddLineRequestV2(string Sku, int Quantity, string? Note, string? PromoCode);

public record ChangeQuantityRequest(int Quantity);

public record ApplyPromoRequest(string Code);

public record PagedResult<T>(IReadOnlyList<T> Items, string? NextCursor, int Total);

public static class Paging
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public static PagedResult<T> Page<T>(IReadOnlyList<T> all, string? cursor, int? size)
    {
        var take = Math.Clamp(size ?? DefaultPageSize, 1, MaxPageSize);
        var skip = int.TryParse(cursor, out var c) ? Math.Max(0, c) : 0;
        var items = all.Skip(skip).Take(take).ToList();
        var next = skip + take < all.Count ? (skip + take).ToString() : null;
        return new PagedResult<T>(items, next, all.Count);
    }
}
