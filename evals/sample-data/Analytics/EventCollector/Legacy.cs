using System.Text;

namespace Shop.Analytics.EventCollector;

/// <summary>The nightly CSV drop that finance used before the warehouse existed.</summary>
[Obsolete("Finance reads the warehouse directly now. Kept until the last consumer of the share is gone.")]
public static class LegacyCsvDrop
{
    public const string FileNamePattern = "events-{0:yyyyMMdd}.csv";

    public static string Format(IEnumerable<OrderSummary> orders)
    {
        var builder = new StringBuilder("order_id;status;total;currency\n");
        foreach (var order in orders)
            builder.Append(order.OrderId).Append(';').Append(order.Status).Append(';').Append(order.TotalCents / 100.0).Append(';').Append(order.Currency).Append('\n');
        return builder.ToString();
    }

    public static string FileNameFor(DateTimeOffset day) => string.Format(FileNamePattern, day);
}

public static class LegacyTopicNames
{
    // Topic names before the "<domain>.<stream>.v<n>" convention. Old replays still refer to them.
    public static readonly IReadOnlyDictionary<string, string> Renamed = new Dictionary<string, string>
    {
        ["order-events"] = "ordering.order-events.v1",
        ["product-changes"] = "catalog.product-changes.v1"
    };

    public static string Current(string name) => Renamed.TryGetValue(name, out var current) ? current : name;
}
