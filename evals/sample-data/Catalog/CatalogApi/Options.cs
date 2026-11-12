namespace Shop.Catalog.CatalogApi;

/// <summary>Bound from the "ProductCache" section of appsettings.json.</summary>
public class ProductCacheOptions
{
    public const string Section = "ProductCache";

    public bool Enabled { get; set; } = true;
    public TimeSpan Ttl { get; set; } = TimeSpan.FromMinutes(5);
    public int MaxEntries { get; set; } = 5_000;
}

/// <summary>Bound from the "Browse" section. Controls how category pages are cut and sorted.</summary>
public class BrowseOptions
{
    public const string Section = "Browse";

    public string DefaultSort { get; set; } = SortKeys.Newest;
    public int FacetValueLimit { get; set; } = 12;
    public int BreadcrumbDepth { get; set; } = 4;
}

public class RelatedProductsOptions
{
    public const string Section = "Related";

    // Looks like the listing size on purpose: the carousel on a product page shows a full row, not a full page.
    public int Count { get; set; } = 24;
    public int MinSharedAttributes { get; set; } = 2;
}

public class SitemapOptions
{
    public int UrlsPerFile { get; set; } = 50_000;
    public int PageSize { get; set; } = 48;
    public string BaseUrl { get; set; } = "https://www.shop.example";
}

public class HttpCachingOptions
{
    public const string Section = "HttpCaching";

    // Browsers may reuse a product response for two minutes; a CDN may serve it stale for ten more while it refreshes.
    public int MaxAgeSeconds { get; set; } = 120;
    public int StaleWhileRevalidateSeconds { get; set; } = 600;
    public bool Private { get; set; }
}

public class CatalogApiOptions
{
    public ProductCacheOptions ProductCache { get; set; } = new();
    public BrowseOptions Browse { get; set; } = new();
    public RelatedProductsOptions Related { get; set; } = new();
    public HttpCachingOptions HttpCaching { get; set; } = new();
}
