namespace Shop.Storefront.ContentCms;

public record CmsResponse(int Status, object? Body);

public static class ContentCmsEndpoints
{
    public static async Task<CmsResponse> GetPlacement(ContentCms cms, string placement, DateTimeOffset now)
    {
        if (!PlacementNames.All.Contains(placement)) return new CmsResponse(404, null);

        var banners = await cms.BannersFor(placement, now);
        CmsMetrics.BannersServed.Add(banners.Count);
        return new CmsResponse(200, BannerMapper.ToViews(banners, now));
    }

    public static async Task<CmsResponse> GetLandingPage(ContentCms cms, string slug, string? locale)
    {
        var page = await cms.LandingPage(slug, locale ?? "nl-NL");
        return page is null ? new CmsResponse(404, null) : new CmsResponse(200, page);
    }
}
