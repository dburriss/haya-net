namespace Shop.Shipping.OrderTracking;

/// <summary>Carriers are optimistic, so the customer sees the estimate pushed back a little.</summary>
public static class EtaDisplay
{
    public const int PadHours = 12;

    public static DateTimeOffset Shown(DateTimeOffset carrierEstimate) => carrierEstimate.AddHours(PadHours);
}

public class EtaPresenter
{
    public string Describe(DateTimeOffset carrierEstimate) =>
        $"Expected by {EtaDisplay.Shown(carrierEstimate):ddd d MMM HH:mm}";
}
