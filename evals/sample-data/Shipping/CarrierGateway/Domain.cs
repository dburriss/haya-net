namespace Shop.Shipping.CarrierGateway;

public enum Carrier
{
    Dhl,
    PostNl
}

public class CarrierUnavailableException(string message) : Exception(message);

public static class CarrierRouting
{
    public const decimal HeavyParcelKg = 30m;

    public static Carrier Choose(BookingRequest request)
    {
        if (request.Destination.CountryCode != "NL") return Carrier.Dhl;
        return request.WeightKg > HeavyParcelKg ? Carrier.Dhl : Carrier.PostNl;
    }

    // Only a domestic parcel that DHL could not take is moved to PostNL. Heavy and foreign parcels fail.
    public static Carrier? FallbackFor(Carrier failed, BookingRequest request)
    {
        var domestic = request.Destination.CountryCode == "NL";
        return failed == Carrier.Dhl && domestic && request.WeightKg <= HeavyParcelKg ? Carrier.PostNl : null;
    }
}

public static class BookingValidator
{
    public const decimal MaxWeightKg = 70m;

    public static string? Validate(BookingRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.OrderId)) return "An order id is required";
        if (request.WeightKg <= 0 || request.WeightKg > MaxWeightKg) return $"Weight must be up to {MaxWeightKg} kg";
        if (request.Destination.CountryCode.Length != 2) return "Country must be a two letter code";
        return null;
    }
}
