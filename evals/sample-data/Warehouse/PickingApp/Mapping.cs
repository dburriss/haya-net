namespace Shop.Warehouse.PickingApp;

/// <summary>Printed on the label that goes on the tote. Not the same shape as the pick list view.</summary>
public record PickLabel(string OrderId, string PickerId, int Units, int Lines, string? ToteId);

public record PickSummary(string OrderId, int UnitsRequested, int UnitsPicked, int LinesShort);

public record PickSnapshot(string OrderId, IReadOnlyDictionary<string, int> Picked, DateTimeOffset At);

public static class PickMapper
{
    public static PickSummary Summarise(PickList list, IEnumerable<PickLine> lines)
    {
        var all = lines.ToList();
        var requested = all.Sum(l => l.Quantity);
        var picked = list.Picked().Sum(l => l.Quantity);
        var shortLines = all.Count(l => list.PickedOf(l.Sku) < l.Quantity);
        return new PickSummary(list.OrderId, requested, picked, shortLines);
    }

    public static PickLabel ToLabel(PickSession session, PickSummary summary) =>
        new(session.OrderId, session.PickerId, summary.UnitsPicked, summary.LinesShort, session.ToteId);

    public static PickSnapshot ToSnapshot(PickList list, DateTimeOffset now) =>
        new(list.OrderId, list.Picked().ToDictionary(l => l.Sku, l => l.Quantity), now);
}

public static class LabelFormatter
{
    public static string Render(PickLabel label)
    {
        var tote = label.ToteId is null ? "NO TOTE" : $"TOTE {label.ToteId}";
        var flag = label.Lines > 0 ? $" ({label.Lines} short)" : "";
        return $"{label.OrderId} | {tote} | {label.Units} units{flag} | {label.PickerId}";
    }
}
