using Npgsql;

namespace Shop.Shipping.ShipmentApi;

public record ShipmentListItem(Guid Id, string OrderId, ShipmentStatus Status, DateTimeOffset CreatedAt);

public static class ShipmentReportSql
{
    public const string Stuck = """
        select id, order_id, status, created_at
        from shipments
        where status = @status and created_at < @before
        order by created_at
        limit @limit
        """;

    public const string ByStatusCount = "select status, count(*) from shipments group by status";

    public const string Audit = """
        insert into shipment_audit (shipment_id, from_status, to_status, changed_at)
        values (@id, @from, @to, @at)
        """;
}

public interface IShipmentReports
{
    Task<IReadOnlyList<ShipmentListItem>> StuckIn(ShipmentStatus status, DateTimeOffset before, int limit, CancellationToken ct = default);

    Task<IReadOnlyDictionary<ShipmentStatus, int>> CountByStatus(CancellationToken ct = default);

    Task Audit(Guid id, ShipmentStatus from, ShipmentStatus to, DateTimeOffset at, CancellationToken ct = default);
}

public class ShipmentReports(NpgsqlDataSource dataSource) : IShipmentReports
{
    public async Task<IReadOnlyList<ShipmentListItem>> StuckIn(
        ShipmentStatus status, DateTimeOffset before, int limit, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(ShipmentReportSql.Stuck);
        command.Parameters.Add(new NpgsqlParameter("status", status.ToString()));
        command.Parameters.Add(new NpgsqlParameter("before", before));
        command.Parameters.Add(new NpgsqlParameter("limit", limit));

        var items = new List<ShipmentListItem>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            items.Add(new ShipmentListItem(
                reader.GetFieldValue<Guid>(0),
                reader.GetFieldValue<string>(1),
                Enum.Parse<ShipmentStatus>(reader.GetFieldValue<string>(2)),
                reader.GetFieldValue<DateTimeOffset>(3)));
        }

        return items;
    }

    public async Task<IReadOnlyDictionary<ShipmentStatus, int>> CountByStatus(CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(ShipmentReportSql.ByStatusCount);
        var counts = new Dictionary<ShipmentStatus, int>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[Enum.Parse<ShipmentStatus>(reader.GetFieldValue<string>(0))] = reader.GetFieldValue<int>(1);
        return counts;
    }

    public async Task Audit(Guid id, ShipmentStatus from, ShipmentStatus to, DateTimeOffset at, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(ShipmentReportSql.Audit);
        command.Parameters.Add(new NpgsqlParameter("id", id));
        command.Parameters.Add(new NpgsqlParameter("from", from.ToString()));
        command.Parameters.Add(new NpgsqlParameter("to", to.ToString()));
        command.Parameters.Add(new NpgsqlParameter("at", at));
        await command.ExecuteNonQueryAsync(ct);
    }
}
