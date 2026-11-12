namespace Shop.Ordering.OrdersViewDb;

public record ViewColumn(string Name, string SqlType, bool Nullable);

public static class ViewSchema
{
    public static IReadOnlyList<ViewColumn> Columns { get; } = new[]
    {
        new ViewColumn("order_id", "uuid", false),
        new ViewColumn("customer_id", "text", false),
        new ViewColumn("status", "text", false),
        new ViewColumn("line_count", "int", false),
        new ViewColumn("total_cents", "bigint", false),
        new ViewColumn("last_event_at", "timestamptz", false),
        new ViewColumn("last_event_offset", "bigint", false)
    };

    public static string ColumnList() => string.Join(", ", Columns.Select(c => c.Name));
}
