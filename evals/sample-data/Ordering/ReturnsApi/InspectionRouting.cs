namespace Shop.Ordering.ReturnsApi;

public record ReturnParcel(string ReturnId, int WeightGrams, int ValueCents, bool Fragile);

public interface IInspectionLane
{
    string Name { get; }
    int Stations { get; }
}

public sealed class FragileLane : IInspectionLane
{
    public string Name => "fragile";
    public int Stations => 2;
}

public sealed class StandardLane : IInspectionLane
{
    public string Name => "standard";
    public int Stations => 6;
}

public static class ValueTiers
{
    public const int PremiumEuros = 600;
    public const int PremiumCents = PremiumEuros * 100;
}

public static class BulkRules
{
    public const int MinKg = 15;
    public const int MinGrams = MinKg * 1000;
}

public sealed class HighValueLane : IInspectionLane
{
    public string Name => "high-value";
    public int Stations => 1;
}

public sealed class BulkLane : IInspectionLane
{
    public string Name => "bulk";
    public int Stations => 3;
}

/// <summary>Chooses the desk where a returned parcel is opened and checked. The first arm that matches decides.</summary>
public static class InspectionRouting
{
    public static IInspectionLane LaneFor(ReturnParcel parcel) => parcel switch
    {
        { ValueCents: > ValueTiers.PremiumCents } => new HighValueLane(),
        { WeightGrams: >= BulkRules.MinGrams } => new BulkLane(),
        { Fragile: true } => new FragileLane(),
        _ => new StandardLane()
    };
}
