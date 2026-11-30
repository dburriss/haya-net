using System.Globalization;
using System.Text.RegularExpressions;

namespace Shop.Ordering.BasketApi;

/// <summary>Stock keeping unit as the catalogue writes it: upper case letters, digits and dashes.</summary>
public readonly record struct Sku
{
    private static readonly Regex Shape = new("^[A-Z0-9]{2,6}(-[A-Z0-9]{1,8}){0,3}$", RegexOptions.Compiled);

    public string Value { get; }

    private Sku(string value) => Value = value;

    public static bool TryParse(string? text, out Sku sku)
    {
        sku = default;
        var normalised = text?.Trim().ToUpperInvariant();
        if (normalised is null || !Shape.IsMatch(normalised)) return false;
        sku = new Sku(normalised);
        return true;
    }

    public static Sku Parse(string text) =>
        TryParse(text, out var sku) ? sku : throw new FormatException($"'{text}' is not a sku");

    public string Family => Value.Split('-')[0];

    public override string ToString() => Value;
}

public readonly record struct Quantity(int Value)
{
    public static Quantity One => new(1);

    public static bool TryParse(string? text, out Quantity quantity)
    {
        quantity = default;
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1) return false;
        quantity = new Quantity(n);
        return true;
    }

    public Quantity Plus(Quantity other) => new(Value + other.Value);
}

public readonly record struct CurrencyCode
{
    private static readonly HashSet<string> Known = ["EUR", "GBP", "USD", "SEK", "NOK", "DKK"];

    public string Value { get; }

    private CurrencyCode(string value) => Value = value;

    public static CurrencyCode Parse(string text)
    {
        var upper = text.Trim().ToUpperInvariant();
        return Known.Contains(upper) ? new CurrencyCode(upper) : throw new FormatException($"Unsupported currency {text}");
    }

    public int Decimals => Value is "SEK" or "NOK" or "DKK" ? 2 : 2;

    public override string ToString() => Value;
}

/// <summary>Promotion code typed by the customer: PREFIX-NNNN, case insensitive, dashes optional.</summary>
public readonly record struct PromoCode
{
    public string Value { get; }

    private PromoCode(string value) => Value = value;

    public static bool TryParse(string? text, out PromoCode code)
    {
        code = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var compact = text.Replace("-", "").Replace(" ", "").ToUpperInvariant();
        if (compact.Length is < 6 or > 12 || !compact.All(char.IsLetterOrDigit)) return false;
        code = new PromoCode(compact);
        return true;
    }

    public string Display => Value.Length > 4 ? $"{Value[..^4]}-{Value[^4..]}" : Value;
}

public static class MoneyParsing
{
    public static bool TryParse(string? text, string currency, out Money money)
    {
        money = Money.Zero(currency);
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount < 0) return false;
        money = new Money(Math.Round(amount, 2, MidpointRounding.ToEven), currency);
        return true;
    }

    public static Money Sum(IEnumerable<Money> items, string currency) =>
        items.Aggregate(Money.Zero(currency), (a, b) => a.Plus(b));

    public static Money Percent(Money amount, decimal percent) =>
        amount with { Amount = Math.Round(amount.Amount * percent / 100m, 2, MidpointRounding.AwayFromZero) };
}
