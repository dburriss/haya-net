namespace Shop.Catalog.PricingService;

public record Money(decimal Amount, string Currency);

public class CurrencyConverter(CurrencyOptions options)
{
    public Money Convert(Money from, string to)
    {
        if (string.Equals(from.Currency, to, StringComparison.OrdinalIgnoreCase)) return from;

        var rate = RateFor(to) / RateFor(from.Currency);

        // Banker's rounding: converting a long list of prices must not drift upwards on every .005.
        return new Money(Math.Round(from.Amount * rate, 2, MidpointRounding.ToEven), to.ToUpperInvariant());
    }

    public IReadOnlyList<PricedItem> ConvertAll(IEnumerable<PricedItem> items, string from, string to) =>
        items.Select(i => new PricedItem { Sku = i.Sku, Price = Convert(new Money(i.Price, from), to).Amount }).ToList();

    private decimal RateFor(string currency) =>
        options.Rates.TryGetValue(currency.ToUpperInvariant(), out var rate)
            ? rate
            : throw new UnsupportedCurrencyException(currency);
}
