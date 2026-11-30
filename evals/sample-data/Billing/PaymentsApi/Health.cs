using Npgsql;

namespace Shop.Billing.PaymentsApi;

public record HealthReport(bool Healthy, IReadOnlyDictionary<string, string> Checks);

public class PaymentsHealthCheck(NpgsqlDataSource dataSource, AttemptSweeper sweeper)
{
    public async Task<HealthReport> Check()
    {
        var checks = new Dictionary<string, string>();
        try
        {
            var cmd = dataSource.CreateCommand("select 1");
            await cmd.ExecuteNonQueryAsync();
            checks["database"] = "ok";
        }
        catch (Exception ex)
        {
            checks["database"] = ex.GetType().Name;
        }

        // A sweeper that has not run for a while means attempts pile up in `started`.
        checks["sweeper"] = sweeper.LastRun is { } last && DateTimeOffset.UtcNow - last < TimeSpan.FromMinutes(10) ? "ok" : "stale";
        return new HealthReport(checks.Values.All(v => v == "ok"), checks);
    }
}
