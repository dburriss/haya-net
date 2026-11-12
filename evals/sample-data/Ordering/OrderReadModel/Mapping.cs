using System.Text.Json;

namespace Shop.Ordering.OrderReadModel;

/// <summary>Order row as it is read back for the account page.</summary>
public record OrderSummary(string OrderId, string CustomerId, string Status, long TotalCents, int LineCount);

/// <summary>What the support tool shows for an order: the row plus when we last heard of it.</summary>
public record OrderView(OrderSummary Summary, DateTimeOffset LastEventAt, long LastOffset);

public record OrderSnapshot(string OrderId, string Status, long TotalCents);

public static class RowMapper
{
    public static OrderSummary ToSummary(OrdersViewDbRequest row) =>
        new(row.OrderId, row.CustomerId, row.Status, row.TotalCents, row.LineCount);

    public static OrderView ToView(OrdersViewDbRequest row) => new(ToSummary(row), row.At, row.Offset);

    public static OrderSnapshot ToSnapshot(OrdersViewDbRequest row) => new(row.OrderId, row.Status, row.TotalCents);
}

/// <summary>Pulls typed values out of the event body without throwing on missing fields.</summary>
public static class BodyReader
{
    public static string? Text(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static decimal? Number(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var v) && v.TryGetDecimal(out var d) ? d : null;

    public static int ArrayLength(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.GetArrayLength() : 0;
}

public static class OffsetMath
{
    public static long Lag(long highWatermark, long committed) => Math.Max(0, highWatermark - committed);

    public static bool IsNewer(long stored, long incoming) => stored < incoming;
}

public static class EventTypeNames
{
    public static readonly string[] Lifecycle = ["OrderPlaced", "OrderCancelled", "OrderReturned"];

    public static bool IsLifecycle(string type) => Array.IndexOf(Lifecycle, type) >= 0;

    [Obsolete("The v0 topic used these names; consumers of v1 never see them.")]
    public static string FromV0(string legacy) => legacy switch
    {
        "order.created" => "OrderPlaced",
        "order.cancelled" => "OrderCancelled",
        _ => legacy
    };
}

public static class ProjectionExtensions
{
    public static bool HasCustomer(this OrdersViewDbRequest row) => !string.IsNullOrEmpty(row.CustomerId);

    public static OrdersViewDbRequest WithLineCount(this OrdersViewDbRequest row, int lines) =>
        new()
        {
            OrderId = row.OrderId,
            CustomerId = row.CustomerId,
            Status = row.Status,
            LineCount = lines,
            TotalCents = row.TotalCents,
            At = row.At,
            Offset = row.Offset
        };
}
