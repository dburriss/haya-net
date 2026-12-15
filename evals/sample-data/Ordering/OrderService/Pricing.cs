namespace Shop.Ordering.OrderService;

public record PricedLine(OrderLine Line, decimal Net, decimal Tax);

/// <summary>Prices a basket into order lines with tax.</summary>
public class PricingCalculator(TaxEngineClient taxEngine)
{
    private readonly Dictionary<string, decimal> _rates = new();

    public async Task<IReadOnlyList<OrderLine>> Price(Basket basket)
    {
        var lines = new List<OrderLine>();
        foreach (var line in basket.Lines)
        {
            var rate = await RateFor(line.TaxClass, basket.Currency);
            lines.Add(new OrderLine(line.Sku, line.Quantity, line.UnitPrice, TaxFor(line, rate)));
        }
        return lines;
    }

    public static decimal Total(IEnumerable<OrderLine> lines) =>
        lines.Sum(l => l.UnitPrice * l.Quantity + l.Tax);

    public static Money TotalIn(string currency, IEnumerable<OrderLine> lines) => new Money(Total(lines), currency).Rounded();

    // Tax is rounded per line, to whole cents with halves going up, and then summed: never rounded on the order total.
    public static decimal TaxFor(BasketLine line, decimal rate) =>
        Math.Round(line.UnitPrice * line.Quantity * rate, 2, MidpointRounding.AwayFromZero);

    private async Task<decimal> RateFor(string taxClass, string currency)
    {
        if (_rates.TryGetValue(taxClass, out var cached)) return cached;
        var reply = await taxEngine.CalculateTax(new TaxEngineRequest { TaxClass = taxClass, Currency = currency });
        _rates[taxClass] = reply.Rate;
        return reply.Rate;
    }
}
