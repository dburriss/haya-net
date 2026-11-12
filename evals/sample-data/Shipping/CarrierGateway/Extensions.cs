using System.Text.RegularExpressions;

namespace Shop.Shipping.CarrierGateway;

public static partial class PostalCodes
{
    [GeneratedRegex(@"^\d{4}\s?[A-Za-z]{2}$")]
    private static partial Regex Dutch();

    public static string Normalise(string countryCode, string postalCode)
    {
        var compact = postalCode.Trim().ToUpperInvariant().Replace(" ", "");
        return countryCode == "NL" && compact.Length == 6 ? $"{compact[..4]} {compact[4..]}" : compact;
    }

    public static bool IsValid(string countryCode, string postalCode) => countryCode switch
    {
        "NL" => Dutch().IsMatch(postalCode.Trim()),
        "BE" or "LU" => postalCode.Trim().Length == 4 && postalCode.Trim().All(char.IsDigit),
        _ => postalCode.Trim().Length is >= 3 and <= 10
    };
}

public static class CarrierExtensions
{
    public static string Code(this Carrier carrier) => carrier == Carrier.Dhl ? "DHL" : "PNL";

    public static BookingRequest WithPostalCodeNormalised(this BookingRequest request) =>
        request with
        {
            Destination = request.Destination with
            {
                PostalCode = PostalCodes.Normalise(request.Destination.CountryCode, request.Destination.PostalCode)
            }
        };
}
