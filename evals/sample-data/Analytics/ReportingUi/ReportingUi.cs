using Google.Cloud.BigQuery.V2;
using Haya;

[assembly: Meta(
    AppName = "ReportingUi",
    Description = "Dashboards for the business",
    System = "Analytics",
    Repository = "shop/reportingui",
    Owner = "Analytics team",
    Technology = "Metabase",
    Kind = AppKind.WebApp,
    Lifecycle = "production",
    Tier = "3")]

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
    AppName = "DataWarehouse",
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
