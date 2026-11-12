using Npgsql;

namespace Shop.Ordering.ReturnsApi;

/// <summary>Returns are kept in the returns schema next to the shared orders cluster.</summary>
public class ReturnLedger(NpgsqlDataSource dataSource)
{
    private const string Insert = """
        insert into returns.return_requests (id, order_id, reason, state, note, created_at)
        values (@id, @order, @reason, @state, @note, now())
        on conflict (id) do nothing
        """;

    private const string OpenFor = """
        select count(*) from returns.return_requests r
        join orders o on o.id = r.order_id
        where o.customer_id = @customer and r.state = 'Accepted'
        """;

    private const string MarkRefunded = "update returns.return_requests set state = 'Refunded', refunded_at = now() where id = @id";

    private const string Recent = """
        select id, order_id, reason, state, note from returns.return_requests
        where created_at >= @since order by created_at desc limit 100
        """;

    public async Task Save(ReturnRequest request)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("id", request.Id));
        cmd.Parameters.Add(new NpgsqlParameter("order", request.OrderId));
        cmd.Parameters.Add(new NpgsqlParameter("reason", request.Reason.ToString()));
        cmd.Parameters.Add(new NpgsqlParameter("state", request.State.ToString()));
        cmd.Parameters.Add(new NpgsqlParameter("note", request.Note));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> OpenCount(string customerId)
    {
        var cmd = dataSource.CreateCommand(OpenFor);
        cmd.Parameters.Add(new NpgsqlParameter("customer", customerId));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
    }

    public async Task Refunded(string returnId)
    {
        var cmd = dataSource.CreateCommand(MarkRefunded);
        cmd.Parameters.Add(new NpgsqlParameter("id", returnId));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<ReturnRequest>> Since(DateTimeOffset since)
    {
        var cmd = dataSource.CreateCommand(Recent);
        cmd.Parameters.Add(new NpgsqlParameter("since", since));
        await using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<ReturnRequest>();
        while (await reader.ReadAsync())
        {
            list.Add(new ReturnRequest(
                reader.GetFieldValue<string>(0),
                reader.GetFieldValue<string>(1),
                Enum.Parse<ReturnReason>(reader.GetFieldValue<string>(2)),
                Enum.Parse<ReturnState>(reader.GetFieldValue<string>(3)),
                reader.IsDBNull(4) ? null : reader.GetFieldValue<string>(4)));
        }
        return list;
    }
}
