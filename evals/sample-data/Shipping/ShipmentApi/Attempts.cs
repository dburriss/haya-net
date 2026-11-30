namespace Shop.Shipping.ShipmentApi;

public static class AttemptBudget
{
    public const int Base = 3;
}

public static class LabelRetry
{
    public static int Attempts => AttemptBudget.Base + 1;
}

/// <summary>A label is booked with the preferred carrier and, when that fails, with the fallback one.</summary>
public static class CarrierPair
{
    public const int Count = 2;
}

public static class LabelRequestCeiling
{
    public static int MaxCalls => LabelRetry.Attempts * CarrierPair.Count;
}
