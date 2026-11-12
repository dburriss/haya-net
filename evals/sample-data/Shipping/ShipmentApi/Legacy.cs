namespace Shop.Shipping.ShipmentApi;

[Obsolete("Kilogram weights were replaced by whole grams in 2022.")]
public static class LegacyWeight
{
    public static int ToGrams(decimal kilograms) => (int)(kilograms * 1000m);
}

public static class LegacyStatusNames
{
    private static readonly Dictionary<string, ShipmentStatus> Old = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NEW"] = ShipmentStatus.Created,
        ["LABELLED"] = ShipmentStatus.Booked,
        ["PACKED"] = ShipmentStatus.Ready,
        ["WITH_CARRIER"] = ShipmentStatus.Collected,
        ["DONE"] = ShipmentStatus.Delivered,
        ["PROBLEM"] = ShipmentStatus.Exception
    };

    public static ShipmentStatus Parse(string old) =>
        Old.TryGetValue(old, out var status) ? status : throw new FormatException($"Unknown legacy status {old}");
}
