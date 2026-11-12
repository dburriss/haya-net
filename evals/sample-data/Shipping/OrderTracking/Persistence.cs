using Npgsql;

namespace Shop.Shipping.OrderTracking;

public record ScanRow(Guid ShipmentId, string Code, DateTimeOffset At, string Description);

public static class ScanHistorySql
{
    public const string Insert = """
        insert into shipment_scans (shipment_id, code, scanned_at, description)
        values (@shipment_id, @code, @scanned_at, @description)
        on conflict (shipment_id, code, scanned_at) do nothing
        """;

    public const string ForShipment = """
        select shipment_id, code, scanned_at, description
        from shipment_scans where shipment_id = @shipment_id
        order by scanned_at desc limit @limit
        """;

    public const string NeverPolled = """
        select id, order_id, status, tracking_number, polled_at, last_scan
        from shipments
        where polled_at is null and status in ('Booked', 'Ready', 'Collected')
        limit @limit
        """;
}

public interface IScanHistory
{
    Task Save(ScanRow row, CancellationToken ct = default);

    Task<IReadOnlyList<ScanRow>> For(Guid shipmentId, int limit, CancellationToken ct = default);
}

public class ScanHistory(NpgsqlDataSource dataSource) : IScanHistory
{
    public async Task Save(ScanRow row, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(ScanHistorySql.Insert);
        command.Parameters.Add(new NpgsqlParameter("shipment_id", row.ShipmentId));
        command.Parameters.Add(new NpgsqlParameter("code", row.Code));
        command.Parameters.Add(new NpgsqlParameter("scanned_at", row.At));
        command.Parameters.Add(new NpgsqlParameter("description", row.Description));
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<ScanRow>> For(Guid shipmentId, int limit, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(ScanHistorySql.ForShipment);
        command.Parameters.Add(new NpgsqlParameter("shipment_id", shipmentId));
        command.Parameters.Add(new NpgsqlParameter("limit", limit));

        var rows = new List<ScanRow>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new ScanRow(
                reader.GetFieldValue<Guid>(0),
                reader.GetFieldValue<string>(1),
                reader.GetFieldValue<DateTimeOffset>(2),
                reader.GetFieldValue<string>(3)));
        }

        return rows;
    }
}
