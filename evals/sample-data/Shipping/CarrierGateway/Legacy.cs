namespace Shop.Shipping.CarrierGateway;

[Obsolete("UPS was dropped in 2023. Kept only so old booking rows still parse.")]
public static class LegacyUpsCodes
{
    public static string ServiceFor(decimal weightKg) => weightKg <= 5m ? "11" : "65";
}

public static class LegacyTrackingFormat
{
    /// <summary>Barcodes booked before the PostNL migration have no country suffix; add it so tracking can route them.</summary>
    public static string WithCountry(string barcode, string countryCode) =>
        barcode.EndsWith(countryCode, StringComparison.OrdinalIgnoreCase) ? barcode : barcode + countryCode;
}
