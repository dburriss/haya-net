namespace Shop.Warehouse.PickingApp;

public static class PickingExtensions
{
    public static IEnumerable<PickLine> Merged(this IEnumerable<PickLine> lines) =>
        lines.GroupBy(l => l.Sku).Select(g => new PickLine(g.Key, g.Sum(l => l.Quantity)));

    public static int Units(this IEnumerable<PickedLine> lines) => lines.Sum(l => l.Quantity);

    public static bool Is(this PickResult result, string outcome) => result.Outcome == outcome;

    public static string Initials(this string pickerId) =>
        string.Concat(pickerId.Split('.', '-', '_').Where(p => p.Length > 0).Select(p => char.ToUpperInvariant(p[0])));
}
