namespace Shop.Shipping.OrderTracking;

public class TrackingLockedException(string orderId, DateTimeOffset until)
    : Exception($"Tracking for {orderId} is locked until {until:HH:mm}")
{
    public DateTimeOffset Until { get; } = until;
}

public class PostalCodeMismatchException() : Exception("The postal code does not match the order");

public class ScanFormatException(string code) : FormatException($"Unrecognised scan code '{code}'");
