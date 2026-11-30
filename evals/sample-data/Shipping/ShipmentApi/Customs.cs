namespace Shop.Shipping.ShipmentApi;

public record CustomsDeclaration(string ContentsDescription, decimal DeclaredValue, string Currency);

public static class CustomsRules
{
    // Customs paperwork is only needed outside the EU customs union; the list is the 27 member states.
    private static readonly HashSet<string> EuCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE",
        "IT", "LV", "LT", "LU", "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE"
    };

    public static bool RequiresDeclaration(Address destination) => !EuCountries.Contains(destination.CountryCode);

    public static void EnsureDeclared(Address destination, CustomsDeclaration? declaration)
    {
        if (RequiresDeclaration(destination) && declaration is null)
            throw new CustomsDeclarationMissingException(destination.CountryCode);
    }

    public static bool IsHighValue(CustomsDeclaration declaration) => declaration.DeclaredValue > 1000m;
}

public static class DispatchHolidays
{
    private static readonly HashSet<DateOnly> Closed =
    [
        new(2026, 1, 1), new(2026, 4, 27), new(2026, 12, 25), new(2026, 12, 26)
    ];

    public static bool IsClosed(DateOnly date) => Closed.Contains(date) || date.DayOfWeek == DayOfWeek.Sunday;

    public static DateOnly NextOpen(DateOnly from)
    {
        var date = from;
        while (IsClosed(date)) date = date.AddDays(1);
        return date;
    }
}
