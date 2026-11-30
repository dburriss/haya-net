namespace Shop.Warehouse.StockReservation;

/// <summary>What the sweeper works with. Deliberately not the same as <see cref="StockHold"/> in the domain file.</summary>
public record HoldSnapshot(string OrderId, string Sku, int Quantity, DateTimeOffset ExpiresAt, TimeSpan Overdue);

public record HoldSummary(string OrderId, int Lines, int Units, DateTimeOffset LatestExpiry);

public record HoldView(string OrderId, string Text);

public static class HoldMapper
{
    public static StockHold ToHold(HoldRow row) => new(row.OrderId, row.Sku, row.Quantity, row.ExpiresAt);

    public static HoldSnapshot ToSnapshot(HoldRow row, DateTimeOffset now) =>
        new(row.OrderId, row.Sku, row.Quantity, row.ExpiresAt, now - row.ExpiresAt);

    public static HoldSummary Summarise(string orderId, IReadOnlyCollection<HoldRow> rows) =>
        new(orderId, rows.Count, rows.Sum(r => r.Quantity),
            rows.Count == 0 ? DateTimeOffset.MinValue : rows.Max(r => r.ExpiresAt));

    public static HoldView ToView(HoldSummary summary) =>
        new(summary.OrderId, $"{summary.Units} units on {summary.Lines} lines, held until {summary.LatestExpiry:HH:mm}");
}
