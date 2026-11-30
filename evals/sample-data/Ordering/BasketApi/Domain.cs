namespace Shop.Ordering.BasketApi;

public record Money(decimal Amount, string Currency)
{
    public static Money Zero(string currency) => new(0m, currency);

    public Money Times(int factor) => this with { Amount = Amount * factor };

    public Money Plus(Money other)
    {
        if (other.Currency != Currency)
            throw new InvalidOperationException($"Cannot add {other.Currency} to {Currency}");
        return this with { Amount = Amount + other.Amount };
    }
}

public record BasketLine(string Sku, int Quantity, Money UnitPrice, bool Stale = false)
{
    public Money LineTotal => UnitPrice.Times(Quantity);
}

public class Basket(string id, string currency)
{
    private readonly List<BasketLine> _lines = new();

    public string Id { get; } = id;
    public string Currency { get; } = currency;
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public IReadOnlyList<BasketLine> Lines => _lines;

    public void Put(BasketLine line)
    {
        var index = _lines.FindIndex(l => l.Sku == line.Sku);
        if (index >= 0) _lines[index] = line;
        else _lines.Add(line);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Remove(string sku)
    {
        _lines.RemoveAll(l => l.Sku == sku);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public Money Total() =>
        _lines.Aggregate(Money.Zero(Currency), (sum, line) => sum.Plus(line.LineTotal));
}
