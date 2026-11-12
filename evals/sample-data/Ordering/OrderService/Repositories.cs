using Npgsql;

namespace Shop.Ordering.OrderService;

public record StatusRow(string OrderId, string FromStatus, string ToStatus, DateTimeOffset At, string? Actor);

public record AddressRow(string OrderId, string Kind, string Line1, string? Line2, string PostalCode, string City, string Country);

public static class StatusRowMapper
{
    public static StatusRow Read(NpgsqlDataReader r) =>
        new(r.GetFieldValue<string>(0), r.GetFieldValue<string>(1), r.GetFieldValue<string>(2),
            r.GetFieldValue<DateTimeOffset>(3), r.IsDBNull(4) ? null : r.GetFieldValue<string>(4));

    public static StatusChange ToChange(StatusRow row) =>
        new(Enum.Parse<OrderStatus>(row.FromStatus), Enum.Parse<OrderStatus>(row.ToStatus), row.At);
}

public static class AddressRowMapper
{
    public static AddressRow Read(NpgsqlDataReader r) =>
        new(r.GetFieldValue<string>(0), r.GetFieldValue<string>(1), r.GetFieldValue<string>(2),
            r.IsDBNull(3) ? null : r.GetFieldValue<string>(3), r.GetFieldValue<string>(4), r.GetFieldValue<string>(5), r.GetFieldValue<string>(6));

    public static PostalAddress ToAddress(AddressRow row) => new(row.Line1, row.Line2, row.PostalCode, row.City, row.Country);
}

public class StatusHistoryRepository(NpgsqlDataSource dataSource)
{
    private const string Insert = """
        insert into order_status_history (order_id, from_status, to_status, changed_at, actor)
        values (@order, @from, @to, now(), @actor)
        """;

    private const string ForOrder = """
        select order_id, from_status, to_status, changed_at, actor
        from order_status_history where order_id = @order order by changed_at
        """;

    public async Task Append(string orderId, OrderStatus from, OrderStatus to, string? actor)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        cmd.Parameters.Add(new NpgsqlParameter("from", from.ToString()));
        cmd.Parameters.Add(new NpgsqlParameter("to", to.ToString()));
        cmd.Parameters.Add(new NpgsqlParameter("actor", actor));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<StatusChange>> Load(string orderId)
    {
        var cmd = dataSource.CreateCommand(ForOrder);
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        await using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<StatusChange>();
        while (await reader.ReadAsync()) list.Add(StatusRowMapper.ToChange(StatusRowMapper.Read(reader)));
        return list;
    }
}

public class AddressRepository(NpgsqlDataSource dataSource)
{
    private const string Upsert = """
        insert into order_addresses (order_id, kind, line1, line2, postal_code, city, country)
        values (@order, @kind, @line1, @line2, @code, @city, @country)
        on conflict (order_id, kind) do update set line1 = excluded.line1, line2 = excluded.line2,
          postal_code = excluded.postal_code, city = excluded.city, country = excluded.country
        """;

    private const string Select = "select order_id, kind, line1, line2, postal_code, city, country from order_addresses where order_id = @order";

    public async Task Save(string orderId, string kind, PostalAddress address)
    {
        var cmd = dataSource.CreateCommand(Upsert);
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        cmd.Parameters.Add(new NpgsqlParameter("kind", kind));
        cmd.Parameters.Add(new NpgsqlParameter("line1", address.Line1));
        cmd.Parameters.Add(new NpgsqlParameter("line2", address.Line2));
        cmd.Parameters.Add(new NpgsqlParameter("code", address.PostalCode));
        cmd.Parameters.Add(new NpgsqlParameter("city", address.City));
        cmd.Parameters.Add(new NpgsqlParameter("country", address.CountryCode));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyDictionary<string, PostalAddress>> For(string orderId)
    {
        var cmd = dataSource.CreateCommand(Select);
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        await using var reader = await cmd.ExecuteReaderAsync();
        var map = new Dictionary<string, PostalAddress>();
        while (await reader.ReadAsync())
        {
            var row = AddressRowMapper.Read(reader);
            map[row.Kind] = AddressRowMapper.ToAddress(row);
        }
        return map;
    }
}

/// <summary>Events are written next to the order and forwarded later, so publishing never depends on the broker being up.</summary>
public class OutboxRepository(NpgsqlDataSource dataSource)
{
    private const string Add = "insert into order_outbox (id, order_id, type, payload, created_at) values (@id, @order, @type, @payload, now())";

    private const string Due = """
        select id, order_id, type, payload from order_outbox
        where published_at is null order by created_at limit @batch
        """;

    private const string Done = "update order_outbox set published_at = now() where id = @id";

    public async Task Enqueue(string orderId, string type, string payload)
    {
        var cmd = dataSource.CreateCommand(Add);
        cmd.Parameters.Add(new NpgsqlParameter("id", Guid.NewGuid()));
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        cmd.Parameters.Add(new NpgsqlParameter("type", type));
        cmd.Parameters.Add(new NpgsqlParameter("payload", payload));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<(Guid Id, string OrderId, string Type, string Payload)>> NextBatch(int batch)
    {
        var cmd = dataSource.CreateCommand(Due);
        cmd.Parameters.Add(new NpgsqlParameter("batch", batch));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<(Guid, string, string, string)>();
        while (await reader.ReadAsync())
            rows.Add((reader.GetFieldValue<Guid>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2), reader.GetFieldValue<string>(3)));
        return rows;
    }

    public async Task MarkPublished(Guid id)
    {
        var cmd = dataSource.CreateCommand(Done);
        cmd.Parameters.Add(new NpgsqlParameter("id", id));
        await cmd.ExecuteNonQueryAsync();
    }
}

public class InboxRepository(NpgsqlDataSource dataSource)
{
    private const string Claim = "insert into inbox_messages (message_id, received_at) values (@id, now()) on conflict do nothing returning message_id";

    public async Task<bool> FirstTime(string messageId)
    {
        var cmd = dataSource.CreateCommand(Claim);
        cmd.Parameters.Add(new NpgsqlParameter("id", messageId));
        return await cmd.ExecuteScalarAsync() is not null;
    }
}
