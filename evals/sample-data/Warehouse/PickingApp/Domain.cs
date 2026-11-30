namespace Shop.Warehouse.PickingApp;

public class PickList
{
    private readonly Dictionary<string, int> _requested;
    private readonly Dictionary<string, int> _picked = new();
    private readonly Dictionary<string, string> _shorts = new();

    public PickList(string orderId, IEnumerable<PickLine> lines)
    {
        OrderId = orderId;
        _requested = lines
            .GroupBy(l => l.Sku)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
    }

    public string OrderId { get; }
    public bool HasSku(string sku) => _requested.ContainsKey(sku);
    public int Requested(string sku) => _requested.GetValueOrDefault(sku);
    public int PickedOf(string sku) => _picked.GetValueOrDefault(sku);
    public bool IsClosed(string sku) => _shorts.ContainsKey(sku) || PickedOf(sku) >= Requested(sku);
    public bool IsComplete => _requested.Keys.All(IsClosed);

    public void Record(string sku, int quantity) => _picked[sku] = PickedOf(sku) + quantity;

    public void CloseShort(string sku, string reason) => _shorts[sku] = reason;

    public IReadOnlyList<PickedLine> Picked() =>
        _picked.Where(p => p.Value > 0).Select(p => new PickedLine(p.Key, p.Value)).ToList();
}

public static class PickRules
{
    public const int MaxShortUnits = 2;

    public static PickVerdict CheckScan(PickList list, PickScan scan)
    {
        if (!list.HasSku(scan.Sku)) return PickVerdict.Fail($"{scan.Sku} is not on order {list.OrderId}");
        if (scan.Quantity <= 0) return PickVerdict.Fail("Quantity must be positive");
        if (list.IsClosed(scan.Sku)) return PickVerdict.Fail($"{scan.Sku} is already closed");

        var remaining = list.Requested(scan.Sku) - list.PickedOf(scan.Sku);
        return scan.Quantity > remaining
            ? PickVerdict.Fail($"Only {remaining} of {scan.Sku} still to pick")
            : PickVerdict.Ok;
    }

    public static PickVerdict CheckShort(PickList list, string sku)
    {
        if (!list.HasSku(sku)) return PickVerdict.Fail($"{sku} is not on order {list.OrderId}");

        var missing = list.Requested(sku) - list.PickedOf(sku);
        return missing > MaxShortUnits
            ? PickVerdict.Fail($"{missing} units missing: more than {MaxShortUnits} needs a stock review")
            : PickVerdict.Ok;
    }
}

public record PickVerdict(bool Accepted, string? Reason)
{
    public static readonly PickVerdict Ok = new(true, null);
    public static PickVerdict Fail(string reason) => new(false, reason);
}

public record PickResult(string Outcome, string? ShipmentId, string? Reason)
{
    public static readonly PickResult InProgress = new("in_progress", null, null);
    public static PickResult Rejected(string reason) => new("rejected", null, reason);
    public static PickResult HeldForReview(string reason) => new("held_for_review", null, reason);
    public static PickResult Completed(string shipmentId) => new("completed", shipmentId, null);
}

public record PickLineView(string Sku, int Requested, int? Available);

public record PickListView(string OrderId, IReadOnlyList<PickLineView> Lines)
{
    public static PickListView From(string orderId, IEnumerable<PickLine> lines, IReadOnlyDictionary<string, int?> levels) =>
        new(orderId, lines.Select(l => new PickLineView(l.Sku, l.Quantity, levels.GetValueOrDefault(l.Sku))).ToList());
}
