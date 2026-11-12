namespace Shop.Shipping.OrderTracking;

public static class TrackingExtensions
{
    public static bool IsActive(this Shipment shipment) => shipment.Status is not ("Delivered" or "Exception");

    public static CarrierScan? Latest(this IEnumerable<CarrierScan> scans) => scans.MaxBy(s => s.At);

    public static string Masked(this string trackingNumber) =>
        trackingNumber.Length <= 4 ? trackingNumber : new string('*', trackingNumber.Length - 4) + trackingNumber[^4..];

    public static IEnumerable<CarrierScan> Since(this IEnumerable<CarrierScan> scans, DateTimeOffset moment) =>
        scans.Where(s => s.At > moment);
}
