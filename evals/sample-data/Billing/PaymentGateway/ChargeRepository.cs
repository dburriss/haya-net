using Npgsql;

namespace Shop.Billing.PaymentGateway;

public enum ChargeStatus
{
    Authorised,
    Captured,
    Refunded,
    Disputed,
    Lapsed
}

public record ChargeRow(string ChargeRef, string OrderId, long AmountCents, string Network, ChargeStatus Status, DateTimeOffset UpdatedAt);

public class ChargeRepository(NpgsqlDataSource dataSource)
{
    private const string Upsert = """
        insert into charges (charge_ref, order_id, amount_cents, network, status, updated_at)
        values (@ref, @order, @amount, @network, @status, now())
        on conflict (charge_ref) do update set status = excluded.status, updated_at = now()
        """;

    private const string UpdateStatus = "update charges set status = @status, updated_at = now() where charge_ref = @ref";

    private const string ForOrder = "select charge_ref, order_id, amount_cents, network, status, updated_at from charges where order_id = @order";

    private const string LapsedAuthorisations = """
        select charge_ref from charges
        where status = 'authorised' and updated_at < @cutoff
        """;

    public async Task Save(ChargeRow row)
    {
        var cmd = dataSource.CreateCommand(Upsert);
        cmd.Parameters.Add(new NpgsqlParameter("ref", row.ChargeRef));
        cmd.Parameters.Add(new NpgsqlParameter("order", row.OrderId));
        cmd.Parameters.Add(new NpgsqlParameter("amount", row.AmountCents));
        cmd.Parameters.Add(new NpgsqlParameter("network", row.Network));
        cmd.Parameters.Add(new NpgsqlParameter("status", row.Status.ToString().ToLowerInvariant()));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task SetStatus(string chargeRef, ChargeStatus status)
    {
        var cmd = dataSource.CreateCommand(UpdateStatus);
        cmd.Parameters.Add(new NpgsqlParameter("ref", chargeRef));
        cmd.Parameters.Add(new NpgsqlParameter("status", status.ToString().ToLowerInvariant()));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<ChargeRow>> ForOrderId(string orderId)
    {
        var cmd = dataSource.CreateCommand(ForOrder);
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<ChargeRow>();
        while (await reader.ReadAsync())
            rows.Add(new ChargeRow(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<long>(2),
                reader.GetFieldValue<string>(3), Enum.Parse<ChargeStatus>(reader.GetFieldValue<string>(4), true), reader.GetFieldValue<DateTimeOffset>(5)));
        return rows;
    }

    public async Task<IReadOnlyList<string>> LapsedBefore(DateTimeOffset cutoff)
    {
        var cmd = dataSource.CreateCommand(LapsedAuthorisations);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", cutoff));
        await using var reader = await cmd.ExecuteReaderAsync();
        var refs = new List<string>();
        while (await reader.ReadAsync()) refs.Add(reader.GetFieldValue<string>(0));
        return refs;
    }
}
