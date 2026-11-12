using Npgsql;

namespace Shop.Ordering.OrderReadModel;

/// <summary>Housekeeping SQL for the view database that the projector runs on its own schedule.</summary>
public class ViewMaintenance(NpgsqlDataSource dataSource)
{
    private const string PruneCancelled = """
        delete from order_summaries
        where status = 'Cancelled' and last_event_at < @before
        """;

    private const string CountByStatus = "select status, count(*) from order_summaries group by status";

    private const string HighestOffsetSql = "select coalesce(max(last_event_offset), 0) from order_summaries";

    public async Task<int> PruneCancelledBefore(DateTimeOffset before)
    {
        var cmd = dataSource.CreateCommand(PruneCancelled);
        cmd.Parameters.Add(new NpgsqlParameter("before", before));
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task<Dictionary<string, long>> CountsByStatus()
    {
        var cmd = dataSource.CreateCommand(CountByStatus);
        await using var reader = await cmd.ExecuteReaderAsync();
        var counts = new Dictionary<string, long>();
        while (await reader.ReadAsync()) counts[reader.GetFieldValue<string>(0)] = reader.GetFieldValue<long>(1);
        return counts;
    }

    public async Task<long> HighestOffset()
    {
        var cmd = dataSource.CreateCommand(HighestOffsetSql);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync() ?? 0L);
    }
}
