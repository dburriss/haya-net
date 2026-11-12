using Npgsql;

namespace Shop.Billing.PaymentsApi;

public enum AttemptState
{
    Started,
    Authorised,
    Declined,
    Abandoned
}

public record PaymentAttemptRow(string AttemptId, string OrderId, string IdempotencyKey, long AmountCents, string TokenTail, AttemptState State, DateTimeOffset StartedAt);

/// <summary>Writes one row per payment attempt, for support and for the nightly reconciliation export.</summary>
public class AttemptStore(NpgsqlDataSource dataSource)
{
    private const string Insert = """
        insert into payment_attempts (attempt_id, order_id, idempotency_key, amount_cents, token_tail, state, started_at)
        values (@id, @order, @key, @amount, @tail, @state, @started)
        on conflict (idempotency_key) do nothing
        """;

    private const string SetState = "update payment_attempts set state = @state, finished_at = now() where attempt_id = @id";

    private const string StaleStarted = """
        select attempt_id from payment_attempts
        where state = 'started' and started_at < @cutoff
        order by started_at
        limit 200
        """;

    private const string Purge = "delete from payment_attempts where started_at < @cutoff";

    public async Task<bool> Add(PaymentAttemptRow row)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("id", row.AttemptId));
        cmd.Parameters.Add(new NpgsqlParameter("order", row.OrderId));
        cmd.Parameters.Add(new NpgsqlParameter("key", row.IdempotencyKey));
        cmd.Parameters.Add(new NpgsqlParameter("amount", row.AmountCents));
        cmd.Parameters.Add(new NpgsqlParameter("tail", row.TokenTail));
        cmd.Parameters.Add(new NpgsqlParameter("state", row.State.ToString().ToLowerInvariant()));
        cmd.Parameters.Add(new NpgsqlParameter("started", row.StartedAt));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task Mark(string attemptId, AttemptState state)
    {
        var cmd = dataSource.CreateCommand(SetState);
        cmd.Parameters.Add(new NpgsqlParameter("id", attemptId));
        cmd.Parameters.Add(new NpgsqlParameter("state", state.ToString().ToLowerInvariant()));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<string>> FindStale(DateTimeOffset cutoff)
    {
        var cmd = dataSource.CreateCommand(StaleStarted);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", cutoff));
        await using var reader = await cmd.ExecuteReaderAsync();
        var ids = new List<string>();
        while (await reader.ReadAsync()) ids.Add(reader.GetFieldValue<string>(0));
        return ids;
    }

    public async Task<int> PurgeOlderThan(DateTimeOffset cutoff)
    {
        var cmd = dataSource.CreateCommand(Purge);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", cutoff));
        return await cmd.ExecuteNonQueryAsync();
    }
}
