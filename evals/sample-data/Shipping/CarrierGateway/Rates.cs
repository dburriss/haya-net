namespace Shop.Shipping.CarrierGateway;

public record RateQuote(Carrier Carrier, decimal Base, decimal Surcharges, decimal Total);

/// <summary>Estimates what a booking will cost. The carriers invoice the real amount, this is for the order screen.</summary>
public class RateCard(CarrierOptions options)
{
    // Postal prefixes of the islands and other areas the carriers deliver to on fixed days only.
    private static readonly string[] RemoteAreaPrefixes = ["88", "89", "91", "96"];

    private static readonly (decimal UpToKg, decimal Price)[] Bands =
    [
        (2m, 4.95m), (10m, 6.95m), (23m, 9.95m), (30m, 14.50m), (70m, 29.00m)
    ];

    public bool IsRemote(Address destination) =>
        destination.CountryCode == "NL" && RemoteAreaPrefixes.Any(p => destination.PostalCode.StartsWith(p, StringComparison.Ordinal));

    public decimal ChargeableKg(decimal actualKg, int lengthCm, int widthCm, int heightCm)
    {
        var volumetric = (decimal)lengthCm * widthCm * heightCm / options.Rates.VolumetricDivisor;
        return Math.Max(actualKg, Math.Round(volumetric, 1, MidpointRounding.AwayFromZero));
    }

    public RateQuote Quote(Carrier carrier, BookingRequest request)
    {
        var band = Bands.FirstOrDefault(b => request.WeightKg <= b.UpToKg);
        var baseRate = band.Price == 0m ? Bands[^1].Price : band.Price;

        var surcharges = baseRate * options.Rates.FuelSurchargePercent / 100m;
        if (IsRemote(request.Destination)) surcharges += options.Rates.RemoteAreaSurcharge;
        if (carrier == Carrier.PostNl && request.Destination.CountryCode != "NL") surcharges += 2.25m;

        return new RateQuote(carrier, baseRate, Math.Round(surcharges, 2), Math.Round(baseRate + surcharges, 2));
    }
}
