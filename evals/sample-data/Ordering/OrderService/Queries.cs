using Npgsql;

namespace Shop.Ordering.OrderService;

/// <summary>Read side SQL for the order tables. Writes go through the order service itself.</summary>
public class OrderQueries(NpgsqlDataSource dataSource)
{
    private const string ByCustomer = """
        select id, customer_id, currency, status, total_cents, version
        from orders
        where customer_id = @customer
        order by placed_at desc
        limit @limit
        """;

    private const string CountToday = """
        select count(*) from orders
        where customer_id = @customer and placed_at >= date_trunc('day', now())
        """;

    private const string UnpaidBefore = """
        select id from orders
        where status = 'Placed' and placed_at < @cutoff
        order by placed_at
        limit @batch
        """;

    private const string LinesOf = "select sku, quantity, unit_price_cents from order_lines where order_id = @id";

    public async Task<IReadOnlyList<Order>> ForCustomer(string customerId, int limit)
    {
        var cmd = dataSource.CreateCommand(ByCustomer);
        cmd.Parameters.Add(new NpgsqlParameter("customer", customerId));
        cmd.Parameters.Add(new NpgsqlParameter("limit", limit));
        await using var reader = await cmd.ExecuteReaderAsync();
        var orders = new List<Order>();
        while (await reader.ReadAsync()) orders.Add(OrderRowMapper.Read(reader));
        return orders;
    }

    public async Task<int> PlacedToday(string customerId)
    {
        var cmd = dataSource.CreateCommand(CountToday);
        cmd.Parameters.Add(new NpgsqlParameter("customer", customerId));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
    }

    public async Task<IReadOnlyList<string>> UnpaidSince(DateTimeOffset cutoff, int batch)
    {
        var cmd = dataSource.CreateCommand(UnpaidBefore);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", cutoff));
        cmd.Parameters.Add(new NpgsqlParameter("batch", batch));
        await using var reader = await cmd.ExecuteReaderAsync();
        var ids = new List<string>();
        while (await reader.ReadAsync()) ids.Add(reader.GetFieldValue<string>(0));
        return ids;
    }

    public async Task<IReadOnlyList<OrderLine>> Lines(string orderId)
    {
        var cmd = dataSource.CreateCommand(LinesOf);
        cmd.Parameters.Add(new NpgsqlParameter("id", orderId));
        await using var reader = await cmd.ExecuteReaderAsync();
        var lines = new List<OrderLine>();
        while (await reader.ReadAsync())
            lines.Add(new OrderLine(reader.GetFieldValue<string>(0), reader.GetFieldValue<int>(1), reader.GetFieldValue<long>(2) / 100m, 0m));
        return lines;
    }
}

/// <summary>Writes the order number sequence; one row per month.</summary>
public class OrderNumberStore(NpgsqlDataSource dataSource)
{
    private const string Next = """
        insert into order_number_sequences (period, last_value) values (@period, 1)
        on conflict (period) do update set last_value = order_number_sequences.last_value + 1
        returning last_value
        """;

    public async Task<long> Allocate(DateTimeOffset at)
    {
        var cmd = dataSource.CreateCommand(Next);
        cmd.Parameters.Add(new NpgsqlParameter("period", at.ToString("yyyyMM")));
        return Convert.ToInt64(await cmd.ExecuteScalarAsync() ?? 1L);
    }
}

/// <summary>Old export query kept for the finance month-end report that still reads the flat file.</summary>
public static class LegacyExport
{
    [Obsolete("Finance reads the order_summaries view now.")]
    public const string FlatFileQuery = "select id, customer_id, status, total_cents from orders where placed_at >= @from and placed_at < @to";
}
