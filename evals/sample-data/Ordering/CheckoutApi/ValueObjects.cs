using System.Text.RegularExpressions;

namespace Shop.Ordering.CheckoutApi;

public readonly record struct Cents(long Value)
{
    public static Cents Zero => new(0);

    public static Cents FromDecimal(decimal amount) => new((long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero));

    public decimal ToDecimal() => Value / 100m;

    public static Cents operator +(Cents a, Cents b) => new(a.Value + b.Value);

    public static Cents operator -(Cents a, Cents b) => new(a.Value - b.Value);

    public override string ToString() => $"{Value / 100}.{Math.Abs(Value % 100):D2}";
}

public enum CardBrand
{
    Unknown,
    Visa,
    Mastercard,
    Amex,
    Maestro
}

public static class CardBrandParser
{
    public static CardBrand FromBin(string bin)
    {
        if (bin.Length < 2) return CardBrand.Unknown;
        if (bin[0] == '4') return CardBrand.Visa;
        if (bin.StartsWith("34", StringComparison.Ordinal) || bin.StartsWith("37", StringComparison.Ordinal)) return CardBrand.Amex;
        if (int.TryParse(bin[..2], out var two) && two is >= 51 and <= 55) return CardBrand.Mastercard;
        if (bin[0] == '5' || bin[0] == '6') return CardBrand.Maestro;
        return CardBrand.Unknown;
    }
}

/// <summary>Billing or delivery address as typed on the checkout form.</summary>
public record Address(string Name, string Street, string HouseNumber, string PostalCode, string City, string Country)
{
    private static readonly Regex Dutch = new("^[1-9][0-9]{3}\\s?[A-Z]{2}$", RegexOptions.Compiled);
    private static readonly Regex Belgian = new("^[1-9][0-9]{3}$", RegexOptions.Compiled);

    public bool HasValidPostalCode() => Country switch
    {
        "NL" => Dutch.IsMatch(PostalCode.ToUpperInvariant()),
        "BE" => Belgian.IsMatch(PostalCode),
        "DE" => PostalCode.Length == 5 && PostalCode.All(char.IsDigit),
        _ => PostalCode.Length >= 3
    };

    public string OneLine() => $"{Street} {HouseNumber}, {PostalCode} {City}, {Country}";

    public static Address? TryParse(string text)
    {
        var parts = text.Split(';', StringSplitOptions.TrimEntries);
        return parts.Length == 6 ? new Address(parts[0], parts[1], parts[2], parts[3], parts[4], parts[5].ToUpperInvariant()) : null;
    }
}

public class AddressValidator
{
    public IReadOnlyList<string> Validate(Address address)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(address.Name)) problems.Add("A name is required");
        if (string.IsNullOrWhiteSpace(address.Street)) problems.Add("A street is required");
        if (string.IsNullOrWhiteSpace(address.HouseNumber)) problems.Add("A house number is required");
        if (!address.HasValidPostalCode()) problems.Add($"The postal code does not fit {address.Country}");
        if (address.Country.Length != 2) problems.Add("Use a two letter country code");
        return problems;
    }
}

public static class PhoneFormat
{
    public static string? Normalise(string? raw, string defaultPrefix = "+31")
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var digits = new string(raw.Where(c => char.IsDigit(c) || c == '+').ToArray());
        if (digits.StartsWith('+')) return digits;
        return digits.StartsWith('0') ? defaultPrefix + digits[1..] : defaultPrefix + digits;
    }
}
