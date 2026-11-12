using Npgsql;

namespace Shop.Identity.AuthApi;

/// <summary>Retries an operation with a doubling delay. The delay function is injected so tests do not wait.</summary>
public class RetryPolicy(int maxAttempts, TimeSpan firstDelay, Func<TimeSpan, Task> delay)
{
    public async Task<T> Run<T>(Func<Task<T>> operation)
    {
        var wait = firstDelay;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (InvalidOperationException) when (attempt < maxAttempts)
            {
                await delay(wait);
                wait *= 2;
            }
        }
    }
}

/// <summary>Deletes refresh tokens that expired a while ago, a batch at a time.</summary>
public class ExpiredTokenSweeper(NpgsqlDataSource dataSource, SweeperOptions options, Func<DateTimeOffset> clock)
{
    private const string DeleteBatch = "delete from refresh_tokens where token_hash in (select token_hash from refresh_tokens where expires_at < @cutoff limit @batch)";
    private static readonly TimeSpan Grace = TimeSpan.FromDays(1);

    public async Task<int> SweepOnce()
    {
        var cmd = dataSource.CreateCommand(DeleteBatch);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", clock() - Grace));
        cmd.Parameters.Add(new NpgsqlParameter("batch", options.BatchSize));
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task RunUntil(CancellationToken stop)
    {
        var policy = new RetryPolicy(options.MaxAttempts, TimeSpan.FromSeconds(2), d => Task.Delay(d, stop));
        while (!stop.IsCancellationRequested)
        {
            var removed = await policy.Run(SweepOnce);
            // A full batch means there is probably more to delete, so go again straight away.
            if (removed < options.BatchSize) await Task.Delay(TimeSpan.FromMinutes(options.IntervalMinutes), stop);
        }
    }
}

public class AuditRetentionJob(NpgsqlDataSource dataSource, Func<DateTimeOffset> clock)
{
    private const string Purge = "delete from login_audit where at < @cutoff";
    private static readonly TimeSpan Keep = TimeSpan.FromDays(180);

    public async Task<int> Run()
    {
        var cmd = dataSource.CreateCommand(Purge);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", clock() - Keep));
        return await cmd.ExecuteNonQueryAsync();
    }
}
