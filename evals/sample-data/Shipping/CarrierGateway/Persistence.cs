using Npgsql;

namespace Shop.Shipping.CarrierGateway;

public record BookingLogRow(string OrderId, Carrier Carrier, string TrackingNumber, decimal WeightKg, DateTimeOffset BookedAt);

public static class BookingLogSql
{
    public const string Insert = """
        insert into carrier_bookings (order_id, carrier, tracking_number, weight_kg, booked_at)
        values (@order_id, @carrier, @tracking_number, @weight_kg, @booked_at)
        on conflict (order_id) do update set carrier = excluded.carrier, tracking_number = excluded.tracking_number
        """;

    public const string ByOrder = """
        select order_id, carrier, tracking_number, weight_kg, booked_at
        from carrier_bookings where order_id = @order_id
        """;

    public const string CountSince = """
        select carrier, count(*) from carrier_bookings where booked_at >= @since group by carrier
        """;
}

public interface IBookingLog
{
    Task Append(BookingLogRow row, CancellationToken ct = default);

    Task<BookingLogRow?> Find(string orderId, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Carrier, int>> CountSince(DateTimeOffset since, CancellationToken ct = default);
}

public class BookingLog(NpgsqlDataSource dataSource) : IBookingLog
{
    public async Task Append(BookingLogRow row, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(BookingLogSql.Insert);
        command.Parameters.Add(new NpgsqlParameter("order_id", row.OrderId));
        command.Parameters.Add(new NpgsqlParameter("carrier", row.Carrier.ToString()));
        command.Parameters.Add(new NpgsqlParameter("tracking_number", row.TrackingNumber));
        command.Parameters.Add(new NpgsqlParameter("weight_kg", row.WeightKg));
        command.Parameters.Add(new NpgsqlParameter("booked_at", row.BookedAt));
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<BookingLogRow?> Find(string orderId, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(BookingLogSql.ByOrder);
        command.Parameters.Add(new NpgsqlParameter("order_id", orderId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;

        return new BookingLogRow(
            reader.GetFieldValue<string>(0),
            Enum.Parse<Carrier>(reader.GetFieldValue<string>(1)),
            reader.GetFieldValue<string>(2),
            reader.GetFieldValue<decimal>(3),
            reader.GetFieldValue<DateTimeOffset>(4));
    }

    public async Task<IReadOnlyDictionary<Carrier, int>> CountSince(DateTimeOffset since, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(BookingLogSql.CountSince);
        command.Parameters.Add(new NpgsqlParameter("since", since));

        var counts = new Dictionary<Carrier, int>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[Enum.Parse<Carrier>(reader.GetFieldValue<string>(0))] = reader.GetFieldValue<int>(1);
        return counts;
    }
}
