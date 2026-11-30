using System.Text.Json;

namespace Shop.Ordering.OrderService;

public class OrderServiceOptions
{
    public const string Section = "Orders";

    public LimitOptions Limits { get; init; } = new();
    public SweepOptions Sweep { get; init; } = new();
    public string NumberPrefix { get; init; } = "SH";
    public long ManualReviewAboveCents { get; init; } = 250_000;
    public bool PublishCancellations { get; init; } = true;
}

public class LimitOptions
{
    public int MaxOrdersPerCustomerPerDay { get; init; } = 10;
    public int MaxLinesPerOrder { get; init; } = 60;
}

public class SweepOptions
{
    public int UnpaidAfterHours { get; init; } = 24;
    public int BatchSize { get; init; } = 200;
    public int IntervalMinutes { get; init; } = 10;
}

public static class OrderSettings
{
    public static OrderServiceOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty(OrderServiceOptions.Section, out var section)) return new OrderServiceOptions();
        return JsonSerializer.Deserialize<OrderServiceOptions>(section.GetRawText(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
               ?? new OrderServiceOptions();
    }
}

/// <summary>Customer-facing order numbers: prefix, year and month, then a zero padded sequence.</summary>
public class OrderNumberFormat(OrderServiceOptions options)
{
    public string Format(DateTimeOffset placedAt, long sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{options.NumberPrefix}-{placedAt:yyyyMM}-{sequence:D6}");

    public bool TryParse(string number, out long sequence)
    {
        sequence = 0;
        var parts = number.Split('-');
        return parts.Length == 3 && parts[0] == options.NumberPrefix && long.TryParse(parts[2], out sequence);
    }
}

/// <summary>An order nobody paid for is dropped after a grace period so the stock can be sold again.</summary>
public class UnpaidOrderPolicy(SweepOptions options)
{
    public static readonly TimeSpan PaymentGrace = TimeSpan.FromHours(48);

    public bool IsAbandoned(Order order, DateTimeOffset placedAt, DateTimeOffset now) =>
        order.Status == OrderStatus.Placed && now - placedAt >= PaymentGrace;

    public TimeSpan Interval => TimeSpan.FromMinutes(options.IntervalMinutes);
}

/// <summary>Large orders are held for a person to look at before the warehouse starts picking.</summary>
public class ReviewPolicy(OrderServiceOptions options)
{
    public bool NeedsManualReview(Order order, long totalCents) =>
        totalCents > options.ManualReviewAboveCents || order.Lines.Count > options.Limits.MaxLinesPerOrder;
}

public class DailyOrderLimit(LimitOptions limits)
{
    public bool Allows(int ordersToday) => ordersToday < limits.MaxOrdersPerCustomerPerDay;
}
