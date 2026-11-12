namespace Shop.Shipping.ShipmentApi;

public static class ShipmentExtensions
{
    public static bool IsDomestic(this Address address) => address.CountryCode.Equals("NL", StringComparison.OrdinalIgnoreCase);

    public static string OneLine(this Address address) =>
        $"{address.Street}, {address.PostalCode} {address.City}, {address.CountryCode}";

    public static int TotalUnits(this PickedConfirmation confirmation) => confirmation.Lines.Sum(l => l.Quantity);

    public static IEnumerable<T> NotNull<T>(this IEnumerable<T?> source) where T : class => source.Where(x => x is not null)!;

    public static DateOnly ToDate(this DateTimeOffset moment, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, zone).DateTime);
}
