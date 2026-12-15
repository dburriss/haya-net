using Google.Cloud.BigQuery.V2;
using Haya;

[assembly: Haya.System("Analytics",
    Description = "Turns the events of every other system into dashboards and reports for the business",
    Owner = "Data team")]

[assembly: App(
    Name = "ReportingUi",
    Description = "Dashboards for the business",
    System = "Analytics",
    Repository = "shop/reportingui",
    Owner = "Analytics team",
    Technology = "Metabase",
    Kind = AppKind.WebApp,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "analytics", "internal-tool" })]

namespace Shop.Analytics.ReportingUi;

[Responsibility(Description = "Shows dashboards and reports")]
public class ReportingUi(DataWarehouseClient warehouse)
{
    // Rendered dashboards are reused for this long, so a tile can be up to 15 minutes old.
    private readonly DashboardCache _cache = new(TimeSpan.FromMinutes(15));

    public async Task<DashboardView> RenderDashboard(string dashboardId, CancellationToken ct)
    {
        var dashboard = Dashboards.Find(dashboardId)
                        ?? throw new KeyNotFoundException($"No dashboard named {dashboardId}");

        var now = DateTimeOffset.UtcNow;
        var cached = _cache.Get(dashboardId, now);
        if (cached is not null)
            return cached;

        var tiles = new List<TileResult>();
        foreach (var tile in dashboard.Tiles)
        {
            var rows = await warehouse.RunTile(tile, ct);
            tiles.Add(TileResult.From(tile, rows));
        }

        var view = new DashboardView(dashboard.Title, tiles, now);
        _cache.Put(dashboardId, view, now);
        return view;
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "BigQuery",
    Protocol = "SQL",
    DataDescription = "Query",
    Description = "Store for analytics data",
    Name = "DataWarehouse",
    System = "Analytics",
    Relationship = Relationship.Internal,
    Repository = "shop/datawarehouse",
    Owner = "Analytics team")]
public class DataWarehouseClient(BigQueryClient bigQuery)
{
    // A tile whose query runs longer than this shows "Data delayed" instead of holding up the page.
    private static readonly TimeSpan QueryBudget = TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyList<IDictionary<string, object?>>?> RunTile(DashboardTile tile, CancellationToken ct)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(QueryBudget);
        try
        {
            return await bigQuery.ExecuteQueryAsync(tile.Sql, budget.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }
}

[User("Analyst",
    Technology = "",
    Protocol = "HTTPS",
    DataDescription = "Reads reports",
    Description = "Reads the sales and stock reports",
    Relationship = Relationship.Internal)]
public class ReportsPage
{
    public string Title(string dashboardId) =>
        Dashboards.Find(dashboardId)?.Title ?? "Unknown report";
}

[User("Reporting Agent",
    Kind = AppKind.Agent,
    Technology = "LLM",
    Protocol = "HTTPS",
    DataDescription = "Pulls weekly figures",
    Description = "LLM agent that summarises the weekly numbers",
    Relationship = Relationship.Internal)]
public class SummaryJob
{
    public static readonly TimeSpan Period = TimeSpan.FromDays(7);
}
