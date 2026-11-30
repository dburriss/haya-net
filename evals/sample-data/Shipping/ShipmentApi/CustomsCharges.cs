namespace Shop.Shipping.ShipmentApi;

/// <summary>Import duty by declared value, in euro cents. A value on a band's upper edge belongs to that band.</summary>
public static class DutyBands
{
    private static readonly (int UpToCents, int BasisPoints)[] Bands =
    [
        (15_000, 0), (50_000, 450), (200_000, 800), (int.MaxValue, 1200)
    ];

    public static int RateFor(int declaredCents)
    {
        foreach (var (upTo, basisPoints) in Bands)
            if (declaredCents <= upTo) return basisPoints;

        return Bands[^1].BasisPoints;
    }
}

public static class DestinationUplift
{
    // Whole percent added to the duty. Countries with a trade agreement pay none.
    public static int Percent(string countryCode) => countryCode switch
    {
        "US" => 10,
        "GB" => 5,
        "CH" or "NO" => 0,
        _ => 15
    };
}

public static class BrokerFee
{
    public const int FlatCents = 695;
    public const int MinimumTotalCents = 1_200;
}

/// <summary>What the customer is asked to pay at the door for a parcel that crosses the customs border.</summary>
public static class CustomsCharge
{
    public static int TotalCents(CustomsDeclaration declaration, Address destination)
    {
        var declaredCents = (int)(declaration.DeclaredValue * 100m);
        var duty = declaredCents * DutyBands.RateFor(declaredCents) / 10_000;
        duty += duty * DestinationUplift.Percent(destination.CountryCode) / 100;

        var total = duty + BrokerFee.FlatCents;
        return Math.Max(total, BrokerFee.MinimumTotalCents);
    }
}
