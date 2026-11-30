namespace Shop.Shipping.CarrierGateway;

public class BookingRejectedException(Carrier carrier, string reason)
    : Exception($"{carrier} rejected the booking: {reason}")
{
    public Carrier Carrier { get; } = carrier;
    public string Reason { get; } = reason;
}

public class InvalidPostalCodeException(string countryCode, string postalCode)
    : ArgumentException($"'{postalCode}' is not a valid postal code for {countryCode}");

public class LabelExpiredException(string trackingNumber)
    : Exception($"The label for {trackingNumber} has expired and must be booked again");

public static class CarrierProblems
{
    public static int StatusFor(Exception ex) => ex switch
    {
        CarrierUnavailableException => 503,
        BookingRejectedException => 422,
        InvalidPostalCodeException => 400,
        LabelExpiredException => 410,
        _ => 500
    };
}
