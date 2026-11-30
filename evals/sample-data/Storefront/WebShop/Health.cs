using System.Diagnostics;

namespace Shop.Storefront.WebShop;

public enum HealthState { Healthy, Degraded, Unhealthy }

public record ProbeResult(string Name, HealthState State, TimeSpan Took, string? Detail = null);

public interface IHealthProbe
{
    string Name { get; }
    Task<ProbeResult> Check(CancellationToken ct);
}

/// <summary>Calls the <c>/health</c> address of an upstream over plain HTTP and measures how long it took.</summary>
public class HttpPingProbe(string name, HttpClient http, string path, TimeSpan degradedAfter) : IHealthProbe
{
    public string Name => name;

    public async Task<ProbeResult> Check(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            using var response = await http.GetAsync(path, ct);
            watch.Stop();
            if (!response.IsSuccessStatusCode) return new ProbeResult(name, HealthState.Unhealthy, watch.Elapsed, $"HTTP {(int)response.StatusCode}");
            return new ProbeResult(name, watch.Elapsed > degradedAfter ? HealthState.Degraded : HealthState.Healthy, watch.Elapsed);
        }
        catch (HttpRequestException ex)
        {
            return new ProbeResult(name, HealthState.Unhealthy, watch.Elapsed, ex.Message);
        }
    }
}

public class HealthReport(IReadOnlyList<ProbeResult> results)
{
    public IReadOnlyList<ProbeResult> Results => results;

    public HealthState Overall => results.Count == 0 ? HealthState.Healthy : results.Max(r => r.State);

    public static async Task<HealthReport> Run(IEnumerable<IHealthProbe> probes, CancellationToken ct)
    {
        var all = await Task.WhenAll(probes.Select(p => p.Check(ct)));
        return new HealthReport(all);
    }
}
