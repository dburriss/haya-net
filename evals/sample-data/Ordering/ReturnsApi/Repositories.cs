using Npgsql;

namespace Shop.Ordering.ReturnsApi;

public record ReturnRow(string Id, string OrderId, string Reason, string State, string? Note, DateTimeOffset CreatedAt);

public record StepRow(string ReturnId, string Step, DateTimeOffset At);

public static class ReturnRowMapper
{
    public static ReturnRow Read(NpgsqlDataReader r) =>
        new(r.GetFieldValue<string>(0), r.GetFieldValue<string>(1), r.GetFieldValue<string>(2), r.GetFieldValue<string>(3),
            r.IsDBNull(4) ? null : r.GetFieldValue<string>(4), r.GetFieldValue<DateTimeOffset>(5));

    public static ReturnRequest ToRequest(ReturnRow row) =>
        new(row.Id, row.OrderId, Enum.Parse<ReturnReason>(row.Reason), Enum.Parse<ReturnState>(row.State), row.Note);

    public static StepRow ReadStep(NpgsqlDataReader r) =>
        new(r.GetFieldValue<string>(0), r.GetFieldValue<string>(1), r.GetFieldValue<DateTimeOffset>(2));
}

public class ReturnStepRepository(NpgsqlDataSource dataSource)
{
    private const string Add = "insert into returns.return_steps (return_id, step, at) values (@id, @step, now())";

    private const string Load = "select return_id, step, at from returns.return_steps where return_id = @id order by at";

    private const string Stuck = """
        select s.return_id, s.step, s.at from returns.return_steps s
        where s.at = (select max(at) from returns.return_steps where return_id = s.return_id)
          and s.step = @step and s.at < @before
        """;

    public async Task Record(string returnId, ReturnStep step)
    {
        var cmd = dataSource.CreateCommand(Add);
        cmd.Parameters.Add(new NpgsqlParameter("id", returnId));
        cmd.Parameters.Add(new NpgsqlParameter("step", step.ToString()));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<StepRow>> History(string returnId)
    {
        var cmd = dataSource.CreateCommand(Load);
        cmd.Parameters.Add(new NpgsqlParameter("id", returnId));
        return await ReadSteps(cmd);
    }

    public async Task<IReadOnlyList<StepRow>> StuckIn(ReturnStep step, DateTimeOffset before)
    {
        var cmd = dataSource.CreateCommand(Stuck);
        cmd.Parameters.Add(new NpgsqlParameter("step", step.ToString()));
        cmd.Parameters.Add(new NpgsqlParameter("before", before));
        return await ReadSteps(cmd);
    }

    private static async Task<IReadOnlyList<StepRow>> ReadSteps(NpgsqlCommand cmd)
    {
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<StepRow>();
        while (await reader.ReadAsync()) rows.Add(ReturnRowMapper.ReadStep(reader));
        return rows;
    }
}

public class ReturnReportQueries(NpgsqlDataSource dataSource)
{
    private const string ByReason = """
        select reason, count(*), coalesce(sum(refund_cents), 0)
        from returns.return_requests where created_at >= @since group by reason order by 2 desc
        """;

    public async Task<IReadOnlyList<(string Reason, long Count, long Cents)>> Breakdown(DateTimeOffset since)
    {
        var cmd = dataSource.CreateCommand(ByReason);
        cmd.Parameters.Add(new NpgsqlParameter("since", since));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<(string, long, long)>();
        while (await reader.ReadAsync())
            rows.Add((reader.GetFieldValue<string>(0), reader.GetFieldValue<long>(1), reader.GetFieldValue<long>(2)));
        return rows;
    }
}

public class ErpOutbox(NpgsqlDataSource dataSource)
{
    private const string Queue = "insert into returns.erp_outbox (return_id, payload, created_at) values (@id, @payload, now()) on conflict (return_id) do nothing";

    private const string Pending = "select return_id, payload from returns.erp_outbox where sent_at is null order by created_at limit @batch";

    private const string Sent = "update returns.erp_outbox set sent_at = now() where return_id = @id";

    public async Task Add(string returnId, string payload)
    {
        var cmd = dataSource.CreateCommand(Queue);
        cmd.Parameters.Add(new NpgsqlParameter("id", returnId));
        cmd.Parameters.Add(new NpgsqlParameter("payload", payload));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<(string ReturnId, string Payload)>> Next(int batch)
    {
        var cmd = dataSource.CreateCommand(Pending);
        cmd.Parameters.Add(new NpgsqlParameter("batch", batch));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<(string, string)>();
        while (await reader.ReadAsync()) rows.Add((reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1)));
        return rows;
    }

    public async Task MarkSent(string returnId)
    {
        var cmd = dataSource.CreateCommand(Sent);
        cmd.Parameters.Add(new NpgsqlParameter("id", returnId));
        await cmd.ExecuteNonQueryAsync();
    }
}
