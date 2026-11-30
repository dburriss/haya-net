namespace Shop.Warehouse.StockLevels;

public enum HealthState
{
    Healthy,
    Degraded,
    Unhealthy
}

public record HealthReport(string Name, HealthState State, string? Detail = null);

public interface IHealthProbe
{
    string Name { get; }
    Task<HealthReport> Check(CancellationToken ct);
}

public class StockSourceProbe(IStockItemRepository items) : IHealthProbe
{
    // A SKU that always exists in every environment; used only to prove the database answers.
    private const string CanarySku = "CANARY-0001";

    public string Name => "stock-source";

    public async Task<HealthReport> Check(CancellationToken ct)
    {
        try
        {
            var rows = await items.Read([CanarySku], ct);
            return rows.Count == 0
                ? new HealthReport(Name, HealthState.Degraded, "Canary SKU missing")
                : new HealthReport(Name, HealthState.Healthy);
        }
        catch (StockSourceUnavailableException ex)
        {
            return new HealthReport(Name, HealthState.Unhealthy, ex.Message);
        }
    }
}

public class WarmupProbe(HotSkuWarmupJob job, StockLevelsOptions options) : IHealthProbe
{
    public string Name => "warmup";

    public Task<HealthReport> Check(CancellationToken ct)
    {
        var failures = job.ConsecutiveFailures;
        var state = failures == 0 ? HealthState.Healthy
            : failures < options.Refresh.MaxConsecutiveFailures ? HealthState.Degraded
            : HealthState.Unhealthy;
        return Task.FromResult(new HealthReport(Name, state, failures == 0 ? null : $"{failures} failed rounds"));
    }
}
