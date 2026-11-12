using System.Text.RegularExpressions;

namespace Shop.Ordering.OrderService;

public readonly record struct OrderId
{
    public Guid Value { get; }

    private OrderId(Guid value) => Value = value;

    public static OrderId New() => new(Guid.NewGuid());

    public static bool TryParse(string? text, out OrderId id)
    {
        id = default;
        if (!Guid.TryParse(text, out var guid)) return false;
        id = new OrderId(guid);
        return true;
    }

    public override string ToString() => Value.ToString("D");
}

public readonly record struct CustomerRef(string Value)
{
    private static readonly Regex Shape = new("^c-[0-9a-f]{8}$", RegexOptions.Compiled);

    public static bool IsValid(string text) => Shape.IsMatch(text);

    public bool IsGuest => Value.StartsWith("g-", StringComparison.Ordinal);
}

public record PostalAddress(string Line1, string? Line2, string PostalCode, string City, string CountryCode)
{
    public string Formatted() =>
        string.Join(", ", new[] { Line1, Line2, $"{PostalCode} {City}", CountryCode }.Where(s => !string.IsNullOrWhiteSpace(s)));

    public static PostalAddress? FromColumns(string? line1, string? line2, string? code, string? city, string? country) =>
        line1 is null || code is null || city is null || country is null ? null : new PostalAddress(line1, line2, code, city, country);
}

public readonly record struct Amount(decimal Value, string Currency)
{
    public static Amount Zero(string currency) => new(0m, currency);

    public Amount Add(Amount other)
    {
        if (other.Currency != Currency) throw new InvalidOperationException($"Cannot add {other.Currency} to {Currency}");
        return this with { Value = Value + other.Value };
    }

    public long ToCents() => (long)Math.Round(Value * 100m, MidpointRounding.AwayFromZero);

    public static Amount FromCents(long cents, string currency) => new(cents / 100m, currency);

    public override string ToString() => $"{Value:0.00} {Currency}";
}

public static class OrderIdentity
{
    public static string RequestKeyFor(string basketId) => $"basket-{basketId}";

    public static bool IsRequestKey(string key) => key.StartsWith("basket-", StringComparison.Ordinal);

    public static string BasketOf(string requestKey) => requestKey["basket-".Length..];
}

public static class TaxClasses
{
    public const string Standard = "standard";
    public const string Reduced = "reduced";
    public const string Zero = "zero";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Standard, Reduced, Zero };

    public static bool IsKnown(string taxClass) => All.Contains(taxClass);
}
