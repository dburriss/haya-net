namespace Shop.Warehouse.PickingApp;

public class PickSessionException(string message) : Exception(message);

public class SessionLimitExceededException(string pickerId, int limit)
    : PickSessionException($"Picker {pickerId} already has {limit} open pick lists");

public class SessionNotFoundException(string orderId)
    : PickSessionException($"No open pick list for order {orderId}");

public class BadBarcodeException(string raw)
    : FormatException($"'{raw}' is not a barcode this scanner profile understands")
{
    public string Raw { get; } = raw;
}
