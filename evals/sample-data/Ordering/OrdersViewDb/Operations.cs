namespace Shop.Ordering.OrdersViewDb;

public record ViewIndex(string Name, string[] Columns, string? Include = null)
{
    public string ToSql(string table) =>
        $"create index {Name} on {table} ({string.Join(", ", Columns)}){(Include is null ? "" : $" include ({Include})")};";
}

public static class ViewIndexes
{
    public static IReadOnlyList<ViewIndex> All { get; } = new[]
    {
        new ViewIndex("ix_order_summaries_customer", ["customer_id", "last_event_at desc"], "status, total_cents"),
        new ViewIndex("ix_order_summaries_status", ["status", "last_event_at"]),
        new ViewIndex("ix_order_summaries_offset", ["last_event_offset"])
    };

    public static IEnumerable<string> Statements() => All.Select(i => i.ToSql(OrdersViewDb.Table));
}

/// <summary>Queries the account pages and the support tool run against the view.</summary>
public static class ViewQueries
{
    public const string RecentForCustomer = """
        select order_id, status, total_cents, last_event_at
        from order_summaries where customer_id = @customer
        order by last_event_at desc limit 20
        """;

    public const string OpenCount = "select count(*) from order_summaries where customer_id = @customer and status in ('Placed', 'Paid')";

    public const string StatusBreakdown = "select status, count(*) from order_summaries group by status order by 2 desc";

    public const string Stalest = "select order_id, last_event_at from order_summaries where status = 'Placed' order by last_event_at limit 50";
}

public record ViewRetention(TimeSpan CancelledKeptFor, TimeSpan DeliveredKeptFor);

public static class ViewMaintenancePlan
{
    public static readonly ViewRetention Retention = new(TimeSpan.FromDays(30), TimeSpan.FromDays(730));

    public static string PruneCancelled =>
        $"delete from {OrdersViewDb.Table} where status = 'Cancelled' and last_event_at < now() - interval '{(int)Retention.CancelledKeptFor.TotalDays} days';";

    public static string PruneDelivered =>
        $"delete from {OrdersViewDb.Table} where status = 'Delivered' and last_event_at < now() - interval '{(int)Retention.DeliveredKeptFor.TotalDays} days';";
}

public static class ViewRoles
{
    public static readonly string[] Readers = ["support_ro", "storefront_ro", "analytics_ro"];
    public const string Writer = "readmodel_rw";

    public static IEnumerable<string> Grants() =>
        Readers.Select(r => $"grant select on {OrdersViewDb.Table} to {r};")
            .Append($"grant select, insert, update on {OrdersViewDb.Table} to {Writer};");
}

public static class ViewSettings
{
    public const int PoolMax = 20;
    public const int StatementTimeoutMs = 2_000;
    public const string ApplicationName = "ordering-view";
}

public static class ColumnDocs
{
    public static IEnumerable<string> Describe() =>
        ViewSchema.Columns.Select(c => $"{c.Name} {c.SqlType}{(c.Nullable ? "" : " not null")}");

    [Obsolete("The v1 view exposed a status_code smallint; consumers moved to the text status.")]
    public static string LegacyStatusCode(string status) => status switch
    {
        "Placed" => "1",
        "Cancelled" => "9",
        _ => "0"
    };
}

public static class RebuildScript
{
    public static IEnumerable<string> Steps() => new[]
    {
        $"truncate {OrdersViewDb.Table};",
        "-- replay the order events topic from the earliest offset",
        $"analyze {OrdersViewDb.Table};"
    };
}

public static class ExtraViewTables
{
    public const string Checkpoints = """
        create table projector_checkpoints (
          group_id text not null, partition int not null, committed_offset bigint not null, saved_at timestamptz not null,
          primary key (group_id, partition)
        );
        """;

    public const string Parked = """
        create table parked_events (
          order_id text not null, event_offset bigint not null, reason text not null, raw text not null,
          parked_at timestamptz not null default now(), resolved_at timestamptz
        );
        """;
}

public static class StatusCounts
{
    public static readonly string[] Tracked = ["Placed", "Paid", "Dispatched", "Delivered", "Cancelled", "ReturnRequested"];

    public static string Query => $"select status, count(*) from {OrdersViewDb.Table} where status in ({string.Join(", ", Tracked.Select(s => $"'{s}'"))}) group by status";
}

public static class PartialIndexes
{
    public const string OpenOrders = $"create index ix_open_orders on order_summaries (last_event_at) where status in ('Placed', 'Paid');";
    public const string ReturnRequests = "create index ix_return_requests on order_summaries (customer_id) where status = 'ReturnRequested';";
}

public record SizeEstimate(long Rows, int BytesPerRow)
{
    public long TotalBytes => Rows * BytesPerRow;
}

public static class Sizing
{
    public const int BytesPerSummaryRow = 210;

    public static SizeEstimate For(long orders) => new(orders, BytesPerSummaryRow);

    public static bool FitsIn(SizeEstimate estimate, long gigabytes) => estimate.TotalBytes < gigabytes * 1_000_000_000L * 6 / 10;
}
