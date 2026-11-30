namespace Shop.Warehouse.StockLevels;

/// <summary>Response of GET stock/summary, used by the internal dashboard.</summary>
public record StockSummaryResponse(string Headline, IReadOnlyList<StockLevelView> Views);

public record SkuLookupResponse(string Sku, bool Found, int? Free, string Label);

/// <summary>HTTP-facing handlers. They translate exceptions into problem details and keep the transport out of the services.</summary>
public class StockEndpointHandlers(IStockItemRepository items, SellableReport report, StockLevelsOptions options, TimeProvider clock)
{
    public async Task<(int Status, object Body)> Summary(IReadOnlyList<string> skus, CancellationToken ct = default)
    {
        if (skus.Count > options.MaxRequestSkus)
            return (400, new ProblemDetails(StockLevelsErrorCodes.TooManySkus, $"At most {options.MaxRequestSkus} skus", 400));

        try
        {
            var views = await report.For(skus, ct);
            var lines = views.Select(v => new StockLevelLine(v.Sku, v.Free, StockLevelPolicy.StatusFor(v.Free)));
            var headline = StockLevelLabels.Describe(StockItemMapper.Summarise(lines));
            return (200, new StockSummaryResponse(headline, views));
        }
        catch (StockLevelsException ex)
        {
            var problem = ProblemDetails.From(ex);
            return (problem.Status, problem);
        }
    }

    public async Task<(int Status, object Body)> Lookup(string rawSku, CancellationToken ct = default)
    {
        var sku = rawSku.ToCanonicalSku();
        if (!SkuConventions.LooksValid(sku))
            return (400, new ProblemDetails(StockLevelsErrorCodes.BadRequest, "Not a sku", 400));

        var rows = await items.Read([sku], ct);
        if (rows.Count == 0) return (404, ProblemDetails.From(new UnknownSkuException(sku)));

        var snapshot = StockItemMapper.ToSnapshot(rows[0], clock.GetUtcNow());
        var view = StockItemMapper.ToView(StockItemMapper.ToLine(snapshot));
        return (200, new SkuLookupResponse(sku, true, snapshot.Free, view.Label));
    }
}

public static class StockRoutes
{
    public const string Levels = "stock/levels";
    public const string Summary = "stock/summary";
    public const string Lookup = "stock/{sku}";
    public const string Health = "healthz";

    public static IEnumerable<string> All => [Levels, Summary, Lookup, Health];
}

public class ReplyCacheHeaders
{
    // Browsers may reuse a reply briefly; the service itself decides how fresh a figure is.
    public static readonly TimeSpan ClientMaxAge = TimeSpan.FromSeconds(5);

    public static string For(StockStatus worst) =>
        worst == StockStatus.OutOfStock ? "no-store" : $"public, max-age={(int)ClientMaxAge.TotalSeconds}";
}
