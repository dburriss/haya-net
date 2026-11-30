namespace Shop.Shipping.OrderTracking;

/// <summary>Padding used by the first tracking page, before the presenter was rewritten.</summary>
[Obsolete("Replaced by EtaDisplay.")]
public static class EtaPadding
{
    public const int Hours = 24;

    public static DateTimeOffset Apply(DateTimeOffset estimate) => estimate.AddHours(Hours);
}
