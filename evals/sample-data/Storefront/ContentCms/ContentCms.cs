using Haya;
using Npgsql;

[assembly: App(
    Name = "ContentCms",
    Description = "Editorial content for the shop",
    System = "Storefront",
    Repository = "shop/contentcms",
    Owner = "Storefront team",
    Technology = "Strapi",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "content" })]

namespace Shop.Storefront.ContentCms;

[Responsibility(Description = "Manages banners and landing pages")]
public class ContentCms(ContentDbClient contentDb)
{
    private readonly BannerScheduler _scheduler = new();
    private readonly BannerCache _cache = new();

    public async Task<IReadOnlyList<Banner>> BannersFor(string placement, DateTimeOffset now)
    {
        if (_cache.TryGet(placement, now, out var cached)) return cached;

        var stored = await contentDb.ReadBanners(placement);
        var live = _scheduler.Live(stored, now);
        _cache.Put(placement, live, now);
        return live;
    }

    public async Task<LandingPage?> LandingPage(string slug, string locale)
    {
        var normalised = LandingPageSlug.Normalise(slug);
        if (normalised is null) return null;

        return await contentDb.ReadPage(normalised, locale);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Read content",
    Description = "Store for editorial content",
    Name = "ContentDb",
    System = "Storefront",
    Relationship = Relationship.Internal,
    Repository = "shop/contentdb",
    Owner = "Storefront team")]
public class ContentDbClient(NpgsqlDataSource dataSource)
{
    private const string ActiveBanners = """
        select id, headline, target, placement, starts_at, ends_at, priority, hidden
        from banners where placement = @placement
        order by priority, starts_at
        """;

    private const string PublishedPage = """
        select slug, title, body from landing_pages
        where slug = @slug and locale = @locale and published
        """;

    public async Task<IReadOnlyList<Banner>> ReadBanners(string placement)
    {
        var cmd = dataSource.CreateCommand(ActiveBanners);
        cmd.Parameters.Add(new NpgsqlParameter("placement", placement));

        var banners = new List<Banner>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            banners.Add(new Banner(
                reader.GetFieldValue<string>(0),
                reader.GetFieldValue<string>(1),
                reader.GetFieldValue<string>(2),
                reader.GetFieldValue<string>(3),
                reader.GetFieldValue<DateTimeOffset>(4),
                reader.GetFieldValue<DateTimeOffset>(5),
                reader.GetFieldValue<int>(6),
                reader.GetFieldValue<bool>(7)));
        }
        return banners;
    }

    public async Task<LandingPage?> ReadPage(string slug, string locale)
    {
        var cmd = dataSource.CreateCommand(PublishedPage);
        cmd.Parameters.Add(new NpgsqlParameter("slug", slug));
        cmd.Parameters.Add(new NpgsqlParameter("locale", locale));

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return new LandingPage(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2));
    }
}
