namespace Shop.Catalog.CatalogApi;

public enum HealthState
{
    Healthy,
    Degraded,
    Unhealthy
}

public record HealthReport(string Name, HealthState State, string? Note);

public interface IReadinessProbe
{
    string Name { get; }
    Task<HealthReport> Check(CancellationToken ct);
}

public class CacheProbe(ProductCache cache) : IReadinessProbe
{
    public string Name => "product-cache";

    public Task<HealthReport> Check(CancellationToken ct)
    {
        var enabled = cache.TryGet<string>("probe", out _) || cache.IsEnabled;
        return Task.FromResult(new HealthReport(Name, enabled ? HealthState.Healthy : HealthState.Degraded, enabled ? null : "cache disabled"));
    }
}

public class ReadinessAggregator(IEnumerable<IReadinessProbe> probes)
{
    public async Task<HealthReport> Run(CancellationToken ct)
    {
        var reports = new List<HealthReport>();
        foreach (var probe in probes) reports.Add(await probe.Check(ct));

        var worst = reports.Select(r => r.State).DefaultIfEmpty(HealthState.Healthy).Max();
        return new HealthReport("catalog-api", worst, string.Join("; ", reports.Where(r => r.Note is not null).Select(r => r.Note)));
    }
}
