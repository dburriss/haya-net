namespace Shop.Storefront.ContentDb;

public record SeedRow(string Table, string Sql);

/// <summary>Rows loaded into every development database so the storefront has something to show.</summary>
public static class DevelopmentSeeds
{
    public static IReadOnlyList<SeedRow> Rows { get; } = new[]
    {
        new SeedRow("banners", """
            insert into banners (id, headline, target, placement, starts_at, ends_at, priority)
            values ('dev-hero-1', 'Summer sale', '/c/summer', 'home-hero', now(), now() + interval '30 days', 1);
            """),
        new SeedRow("landing_pages", """
            insert into landing_pages (slug, locale, title, body, published)
            values ('about-us', 'nl-NL', 'Over ons', 'Welkom bij de winkel.', true);
            """)
    };

    public static IEnumerable<string> StatementsFor(string table) => Rows.Where(r => r.Table == table).Select(r => r.Sql);
}
