using Npgsql;

namespace Shop.Warehouse.StockReservation;

public record HoldRow(string OrderId, string Sku, int Quantity, DateTimeOffset ExpiresAt);

public static class HoldSql
{
    public const string ByOrder = """
        select order_id, sku, quantity, expires_at
        from stock_reservations
        where order_id = @order_id
        order by sku
        """;

    public const string Expired = """
        select order_id, sku, quantity, expires_at
        from stock_reservations
        where expires_at < @cutoff
        order by expires_at
        limit @limit
        """;

    public const string Extend = """
        update stock_reservations set expires_at = @expires_at
        where order_id = @order_id and expires_at > now()
        """;

    public const string CountOpen = "select count(*) from stock_reservations where expires_at >= now()";
}

public interface IHoldStore
{
    Task<IReadOnlyList<HoldRow>> ForOrder(string orderId, CancellationToken ct = default);

    Task<IReadOnlyList<HoldRow>> ExpiredBefore(DateTimeOffset cutoff, int limit, CancellationToken ct = default);

    Task<int> Extend(string orderId, DateTimeOffset expiresAt, CancellationToken ct = default);

    Task<long> OpenCount(CancellationToken ct = default);
}

public class HoldStore(NpgsqlDataSource dataSource) : IHoldStore
{
    public Task<IReadOnlyList<HoldRow>> ForOrder(string orderId, CancellationToken ct = default) =>
        Query(HoldSql.ByOrder, ct, new NpgsqlParameter("order_id", orderId));

    public Task<IReadOnlyList<HoldRow>> ExpiredBefore(DateTimeOffset cutoff, int limit, CancellationToken ct = default) =>
        Query(HoldSql.Expired, ct, new NpgsqlParameter("cutoff", cutoff), new NpgsqlParameter("limit", limit));

    public async Task<int> Extend(string orderId, DateTimeOffset expiresAt, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(HoldSql.Extend);
        command.Parameters.Add(new NpgsqlParameter("order_id", orderId));
        command.Parameters.Add(new NpgsqlParameter("expires_at", expiresAt));
        return await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<long> OpenCount(CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(HoldSql.CountOpen);
        return Convert.ToInt64(await command.ExecuteScalarAsync(ct) ?? 0L);
    }

    private async Task<IReadOnlyList<HoldRow>> Query(string sql, CancellationToken ct, params NpgsqlParameter[] parameters)
    {
        var command = dataSource.CreateCommand(sql);
        command.Parameters.AddRange(parameters);

        var rows = new List<HoldRow>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new HoldRow(
                reader.GetFieldValue<string>(0),
                reader.GetFieldValue<string>(1),
                reader.GetFieldValue<int>(2),
                reader.GetFieldValue<DateTimeOffset>(3)));
        }

        return rows;
    }
}
