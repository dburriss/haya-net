namespace Shop.Ordering.BasketApi;

/// <summary>What the storefront shows in the mini basket in the page header.</summary>
public record BasketSummary(string BasketId, int LineCount, int UnitCount, string Total);

/// <summary>The full basket page, including per line prices and a stale marker.</summary>
public record BasketView(string BasketId, string Currency, IReadOnlyList<BasketLineView> Lines, string Total, bool AnyStale);

public record BasketLineView(string Sku, int Quantity, string UnitPrice, string LineTotal, bool Stale, string? Note);

/// <summary>Frozen copy of a basket taken when the customer starts checkout.</summary>
public record BasketSnapshot(string BasketId, DateTimeOffset TakenAt, IReadOnlyList<BasketLine> Lines, Money Total);

public static class MoneyFormatter
{
    public static string Format(Money money) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{money.Amount:0.00} {money.Currency}");
}

public static class BasketViewMapper
{
    public static BasketView ToView(Basket basket) =>
        new(basket.Id,
            basket.Currency,
            basket.Lines.Select(l => new BasketLineView(l.Sku, l.Quantity, MoneyFormatter.Format(l.UnitPrice), MoneyFormatter.Format(l.LineTotal), l.Stale, null)).ToList(),
            MoneyFormatter.Format(basket.Total()),
            basket.Lines.Any(l => l.Stale));

    public static BasketSummary ToSummary(Basket basket) =>
        new(basket.Id, basket.Lines.Count, basket.Lines.Sum(l => l.Quantity), MoneyFormatter.Format(basket.Total()));

    public static BasketSnapshot Freeze(Basket basket, DateTimeOffset now) =>
        new(basket.Id, now, basket.Lines.ToList(), basket.Total());
}

public static class BasketExtensions
{
    public static int UnitCount(this Basket basket) => basket.Lines.Sum(l => l.Quantity);

    public static bool IsEmpty(this Basket basket) => basket.Lines.Count == 0;

    public static IEnumerable<BasketLine> StaleLines(this Basket basket) => basket.Lines.Where(l => l.Stale);

    public static BasketLine? Cheapest(this Basket basket) =>
        basket.Lines.OrderBy(l => l.UnitPrice.Amount).FirstOrDefault();

    public static Basket WithoutStale(this Basket basket)
    {
        var copy = new Basket(basket.Id, basket.Currency);
        foreach (var line in basket.Lines.Where(l => !l.Stale)) copy.Put(line);
        return copy;
    }
}
