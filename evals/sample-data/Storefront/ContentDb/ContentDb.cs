using Haya;

[assembly: App(
    Name = "ContentDb",
    Description = "Store for editorial content",
    System = "Storefront",
    Repository = "shop/contentdb",
    Owner = "Storefront team",
    Technology = "PostgreSQL",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "content", "storage" })]

namespace Shop.Storefront.ContentDb;

/// <summary>Schema of the editorial content database: banners, landing pages and the migrations that created them.</summary>
[Responsibility(Description = "Stores editorial content")]
public class ContentDb
{
    public static IReadOnlyList<Migration> Migrations { get; } = new[]
    {
        new Migration(1, "create banners", """
            create table banners (
              id text primary key,
              headline text not null,
              target text not null,
              placement text not null,
              starts_at timestamptz not null,
              ends_at timestamptz not null,
              priority int not null check (priority between 0 and 100),
              hidden boolean not null default false,
              check (ends_at > starts_at)
            );
            """),
        new Migration(2, "index banners by placement", "create index ix_banners_placement on banners (placement, priority);"),
        new Migration(3, "create landing pages", """
            create table landing_pages (
              slug text not null,
              locale char(5) not null,
              title text not null,
              body text not null,
              published boolean not null default false,
              primary key (slug, locale)
            );
            """)
    };

    public static int CurrentVersion => Migrations.Max(m => m.Version);
}
