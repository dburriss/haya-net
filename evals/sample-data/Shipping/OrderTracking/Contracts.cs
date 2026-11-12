namespace Shop.Shipping.OrderTracking;

public record CarrierScan(string Code, DateTimeOffset At, string Description);

public class CarrierScanReply
{
    public List<CarrierScan> Scans { get; init; } = new();
}
