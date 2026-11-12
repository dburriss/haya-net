namespace Shop.Analytics.ReportingUi;

public sealed record SiteHealth(string Component, bool Ok, string Detail);

public interface ISiteProbe
{
    Task<SiteHealth> Check(CancellationToken ct);
}

/// <summary>Runs a trivial query through the same path the tiles use.</summary>
public sealed class QueryPathProbe(Func<string, CancellationToken, Task<bool>> runQuery) : ISiteProbe
{
    public const string ProbeSql = "SELECT 1";

    public async Task<SiteHealth> Check(CancellationToken ct)
    {
        try
        {
            return await runQuery(ProbeSql, ct) ? new SiteHealth("warehouse", true, "ok") : new SiteHealth("warehouse", false, "empty answer");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new SiteHealth("warehouse", false, e.Message);
        }
    }
}

public sealed class CacheSizeProbe(Func<int> entries) : ISiteProbe
{
    public Task<SiteHealth> Check(CancellationToken ct) =>
        Task.FromResult(new SiteHealth("cache", entries() < 500, $"{entries()} cached dashboards"));
}

public static class SiteHealthExtensions
{
    public static async Task<IReadOnlyList<SiteHealth>> CheckAll(this IEnumerable<ISiteProbe> probes, CancellationToken ct)
    {
        var results = new List<SiteHealth>();
        foreach (var probe in probes) results.Add(await probe.Check(ct));
        return results;
    }

    public static bool AllOk(this IEnumerable<SiteHealth> results) => results.All(r => r.Ok);
}
