using Npgsql;

namespace Shop.Billing.RefundService;

public record RefundRow(string RefundId, string ChargeId, string OrderId, long AmountCents, string Reason, string Status, DateTimeOffset CreatedAt);

public class RefundRepository(NpgsqlDataSource dataSource)
{
    private const string Insert = """
        insert into refunds (refund_id, charge_id, order_id, amount_cents, reason, status, created_at)
        values (@id, @charge, @order, @amount, @reason, @status, now())
        """;

    private const string ForCharge = "select refund_id, charge_id, order_id, amount_cents, reason, status, created_at from refunds where charge_id = @charge";

    private const string Stuck = """
        select refund_id from refunds
        where status = 'provider_done' and created_at < @cutoff
        """;

    private const string MarkDone = "update refunds set status = 'completed' where refund_id = @id";

    public async Task Add(RefundRow row)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("id", row.RefundId));
        cmd.Parameters.Add(new NpgsqlParameter("charge", row.ChargeId));
        cmd.Parameters.Add(new NpgsqlParameter("order", row.OrderId));
        cmd.Parameters.Add(new NpgsqlParameter("amount", row.AmountCents));
        cmd.Parameters.Add(new NpgsqlParameter("reason", row.Reason));
        cmd.Parameters.Add(new NpgsqlParameter("status", row.Status));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<RefundRow>> ForChargeId(string chargeId)
    {
        var cmd = dataSource.CreateCommand(ForCharge);
        cmd.Parameters.Add(new NpgsqlParameter("charge", chargeId));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<RefundRow>();
        while (await reader.ReadAsync())
            rows.Add(new RefundRow(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2),
                reader.GetFieldValue<long>(3), reader.GetFieldValue<string>(4), reader.GetFieldValue<string>(5), reader.GetFieldValue<DateTimeOffset>(6)));
        return rows;
    }

    // `provider_done` means the money went back but the ledger reversal has not been confirmed yet.
    public async Task<IReadOnlyList<string>> StuckBefore(DateTimeOffset cutoff)
    {
        var cmd = dataSource.CreateCommand(Stuck);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", cutoff));
        await using var reader = await cmd.ExecuteReaderAsync();
        var ids = new List<string>();
        while (await reader.ReadAsync()) ids.Add(reader.GetFieldValue<string>(0));
        return ids;
    }

    public async Task Complete(string refundId)
    {
        var cmd = dataSource.CreateCommand(MarkDone);
        cmd.Parameters.Add(new NpgsqlParameter("id", refundId));
        await cmd.ExecuteNonQueryAsync();
    }
}
