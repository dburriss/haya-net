using System.Text.RegularExpressions;

namespace Shop.Ordering.Common;

/// <summary>A billing or delivery address, with the postal code rules of the countries the shop delivers to.</summary>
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

    public bool IsComplete() =>
        !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(Street) && !string.IsNullOrWhiteSpace(HouseNumber)
        && !string.IsNullOrWhiteSpace(City) && Country.Length == 2 && HasValidPostalCode();

    public string OneLine() => $"{Street} {HouseNumber}, {PostalCode} {City}, {Country}";

    public static Address? TryParse(string text)
    {
        var parts = text.Split(';', StringSplitOptions.TrimEntries);
        return parts.Length == 6
            ? new Address(parts[0], parts[1], parts[2], parts[3], parts[4], parts[5].ToUpperInvariant())
            : null;
    }
}
