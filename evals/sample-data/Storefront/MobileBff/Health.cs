using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Storefront.MobileBff;

public record DependencyStatus(string Name, bool Up, long LatencyMs);

public class DependencyProbe(string name, HttpClient http, string path)
{
    public async Task<DependencyStatus> Check(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            using var response = await http.GetAsync(path, ct);
            return new DependencyStatus(name, response.IsSuccessStatusCode, watch.ElapsedMilliseconds);
        }
        catch (HttpRequestException)
        {
            return new DependencyStatus(name, false, watch.ElapsedMilliseconds);
        }
    }
}

public static class MobileMetrics
{
    private static readonly Meter Meter = new("Shop.Storefront.MobileBff", "1.0");

    public static readonly Counter<long> Requests = Meter.CreateCounter<long>("mobilebff.requests");
    public static readonly Counter<long> UpgradeRequired = Meter.CreateCounter<long>("mobilebff.upgrade_required");
    public static readonly Counter<long> Throttled = Meter.CreateCounter<long>("mobilebff.throttled");
    public static readonly Histogram<double> TokenRefreshSeconds = Meter.CreateHistogram<double>("mobilebff.token_refresh.seconds", "s");
}
