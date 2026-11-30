using Npgsql;

namespace Shop.Ordering.OrderReadModel;

public record SummaryRow(string OrderId, string CustomerId, string Status, int LineCount, long TotalCents, DateTimeOffset LastEventAt, long LastEventOffset);

public static class SummaryRowMapper
{
    public static SummaryRow Read(NpgsqlDataReader r) =>
        new(r.GetFieldValue<string>(0), r.GetFieldValue<string>(1), r.GetFieldValue<string>(2), r.GetFieldValue<int>(3),
            r.GetFieldValue<long>(4), r.GetFieldValue<DateTimeOffset>(5), r.GetFieldValue<long>(6));

    public static OrderSummary ToSummary(SummaryRow row) => new(row.OrderId, row.CustomerId, row.Status, row.TotalCents, row.LineCount);

    public static OrderView ToView(SummaryRow row) => new(ToSummary(row), row.LastEventAt, row.LastEventOffset);
}

/// <summary>Read access for the support tool: lookups that the account pages do not need.</summary>
public class SummaryReader(NpgsqlDataSource dataSource)
{
    private const string One = """
        select order_id, customer_id, status, line_count, total_cents, last_event_at, last_event_offset
        from order_summaries where order_id = @id
        """;

    private const string ByCustomer = """
        select order_id, customer_id, status, line_count, total_cents, last_event_at, last_event_offset
        from order_summaries where customer_id = @customer and last_event_at < @before
        order by last_event_at desc limit @limit
        """;

    private const string ByStatus = """
        select order_id, customer_id, status, line_count, total_cents, last_event_at, last_event_offset
        from order_summaries where status = @status order by last_event_at limit @limit
        """;

    public async Task<SummaryRow?> Get(string orderId)
    {
        var cmd = dataSource.CreateCommand(One);
        cmd.Parameters.Add(new NpgsqlParameter("id", orderId));
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? SummaryRowMapper.Read(reader) : null;
    }

    public async Task<IReadOnlyList<SummaryRow>> ForCustomer(string customerId, DateTimeOffset before, int limit)
    {
        var cmd = dataSource.CreateCommand(ByCustomer);
        cmd.Parameters.Add(new NpgsqlParameter("customer", customerId));
        cmd.Parameters.Add(new NpgsqlParameter("before", before));
        cmd.Parameters.Add(new NpgsqlParameter("limit", limit));
        return await ReadAll(cmd);
    }

    public async Task<IReadOnlyList<SummaryRow>> WithStatus(string status, int limit)
    {
        var cmd = dataSource.CreateCommand(ByStatus);
        cmd.Parameters.Add(new NpgsqlParameter("status", status));
        cmd.Parameters.Add(new NpgsqlParameter("limit", limit));
        return await ReadAll(cmd);
    }

    private static async Task<IReadOnlyList<SummaryRow>> ReadAll(NpgsqlCommand cmd)
    {
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<SummaryRow>();
        while (await reader.ReadAsync()) rows.Add(SummaryRowMapper.Read(reader));
        return rows;
    }
}

public class CheckpointStore(NpgsqlDataSource dataSource)
{
    private const string Save = """
        insert into projector_checkpoints (group_id, partition, committed_offset, saved_at)
        values (@group, @partition, @offset, now())
        on conflict (group_id, partition) do update set committed_offset = excluded.committed_offset, saved_at = now()
        where projector_checkpoints.committed_offset < excluded.committed_offset
        """;

    private const string Load = "select committed_offset from projector_checkpoints where group_id = @group and partition = @partition";

    public async Task Store(string group, int partition, long offset)
    {
        var cmd = dataSource.CreateCommand(Save);
        cmd.Parameters.Add(new NpgsqlParameter("group", group));
        cmd.Parameters.Add(new NpgsqlParameter("partition", partition));
        cmd.Parameters.Add(new NpgsqlParameter("offset", offset));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<long?> Read(string group, int partition)
    {
        var cmd = dataSource.CreateCommand(Load);
        cmd.Parameters.Add(new NpgsqlParameter("group", group));
        cmd.Parameters.Add(new NpgsqlParameter("partition", partition));
        var value = await cmd.ExecuteScalarAsync();
        return value is null ? null : Convert.ToInt64(value);
    }
}

public class ParkedEventStore(NpgsqlDataSource dataSource)
{
    private const string Insert = """
        insert into parked_events (order_id, event_offset, reason, raw, parked_at)
        values (@order, @offset, @reason, @raw, now())
        """;

    private const string Open = "select order_id, event_offset, reason, raw, parked_at from parked_events where resolved_at is null order by parked_at";

    private const string Resolve = "update parked_events set resolved_at = now() where order_id = @order and event_offset = @offset";

    public async Task Add(ParkedEvent item)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("order", item.OrderId));
        cmd.Parameters.Add(new NpgsqlParameter("offset", item.Offset));
        cmd.Parameters.Add(new NpgsqlParameter("reason", item.Reason));
        cmd.Parameters.Add(new NpgsqlParameter("raw", item.Raw));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<ParkedEvent>> OpenItems()
    {
        var cmd = dataSource.CreateCommand(Open);
        await using var reader = await cmd.ExecuteReaderAsync();
        var items = new List<ParkedEvent>();
        while (await reader.ReadAsync())
            items.Add(new ParkedEvent(reader.GetFieldValue<string>(0), reader.GetFieldValue<long>(1), reader.GetFieldValue<string>(2),
                reader.GetFieldValue<DateTimeOffset>(4), reader.GetFieldValue<string>(3)));
        return items;
    }

    public async Task MarkResolved(string orderId, long offset)
    {
        var cmd = dataSource.CreateCommand(Resolve);
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        cmd.Parameters.Add(new NpgsqlParameter("offset", offset));
        await cmd.ExecuteNonQueryAsync();
    }
}
