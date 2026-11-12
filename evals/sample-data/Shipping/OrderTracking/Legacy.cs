namespace Shop.Shipping.OrderTracking;

[Obsolete("Status text now comes from ScanCodes.Decode.")]
public static class LegacyStatusText
{
    public static string For(string code) => code switch
    {
        "DLVR" => "Delivered",
        "OFD" => "Out for delivery",
        _ => "On its way"
    };
}

public static class LegacyReferences
{
    /// <summary>Old tracking links used the numeric part of the order id only.</summary>
    public static string ToOrderId(string numeric) => $"ORD-{numeric.PadLeft(8, '0')}";
}
