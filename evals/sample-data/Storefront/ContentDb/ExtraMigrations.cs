namespace Shop.Storefront.ContentDb;

/// <summary>Migrations added after the first release: revisions, media and the audit trail.</summary>
public static class ExtraMigrations
{
    public static IReadOnlyList<Migration> All { get; } = new[]
    {
        new Migration(4, "create page revisions", """
            create table page_revisions (
              id bigserial primary key,
              slug text not null,
              locale char(5) not null,
              number int not null,
              title text not null,
              body text not null,
              author text not null,
              created_at timestamptz not null default now(),
              unique (slug, locale, number)
            );
            """),
        new Migration(5, "create media assets", """
            create table media_assets (
              id text primary key,
              file_name text not null,
              content_type text not null,
              bytes bigint not null check (bytes > 0),
              width int not null,
              height int not null,
              storage_key text not null,
              deleted_at timestamptz
            );
            """),
        new Migration(6, "create audit trail", """
            create table audit_trail (
              id bigserial primary key,
              actor text not null,
              action text not null,
              subject text not null,
              at timestamptz not null default now()
            );
            create index ix_audit_trail_at on audit_trail (at);
            """)
    };

    public static IEnumerable<Migration> Everything => ContentDb.Migrations.Concat(All).OrderBy(m => m.Version);
}
