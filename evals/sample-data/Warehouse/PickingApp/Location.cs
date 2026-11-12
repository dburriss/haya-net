namespace Shop.Warehouse.PickingApp;

/// <summary>A shelf position written as AISLE-BAY-LEVEL, for example 07-12-3.</summary>
public readonly record struct BinLocation(int Aisle, int Bay, int Level) : IComparable<BinLocation>
{
    public static BinLocation Parse(string text)
    {
        var parts = text.Split('-');
        if (parts.Length != 3) throw new FormatException($"'{text}' is not a bin location");
        return new BinLocation(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]));
    }

    public int CompareTo(BinLocation other)
    {
        var aisle = Aisle.CompareTo(other.Aisle);
        if (aisle != 0) return aisle;
        var bay = Bay.CompareTo(other.Bay);
        return bay != 0 ? bay : Level.CompareTo(other.Level);
    }

    public override string ToString() => $"{Aisle:00}-{Bay:00}-{Level}";
}

public record PickStop(string Sku, int Quantity, BinLocation Where);

public static class WalkRoute
{
    // Pickers walk up one aisle and back down the next, so the second aisle is read from the far end.
    public static IReadOnlyList<PickStop> Order(IEnumerable<PickStop> stops, bool snake = true)
    {
        var ordered = new List<PickStop>();
        foreach (var aisle in stops.GroupBy(s => s.Where.Aisle).OrderBy(g => g.Key))
        {
            var inAisle = aisle.OrderBy(s => s.Where).ToList();
            if (snake && aisle.Key % 2 == 0) inAisle.Reverse();
            ordered.AddRange(inAisle);
        }

        return ordered;
    }

    public static int ZoneOf(BinLocation location, int aislesPerZone) =>
        (location.Aisle - 1) / Math.Max(aislesPerZone, 1) + 1;
}
