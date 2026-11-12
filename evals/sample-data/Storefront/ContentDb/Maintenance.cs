namespace Shop.Storefront.ContentDb;

/// <summary>Housekeeping statements the DBA schedules. Kept next to the schema so they change with it.</summary>
public static class Maintenance
{
    public const string ArchiveEndedBanners = """
        update banners set hidden = true
        where ends_at < now() - interval '7 days' and not hidden
        """;

    public const string VacuumAudit = "vacuum (analyze) audit_trail;";

    public const string OrphanedMedia = """
        select m.id from media_assets m
        where m.deleted_at is null
          and not exists (select 1 from landing_pages p where p.body like '%' || m.id || '%')
        """;

    public const string RevisionCountPerPage = """
        select slug, locale, count(*) as revisions
        from page_revisions group by slug, locale order by revisions desc
        """;
}

public static class SchemaCatalog
{
    public static readonly IReadOnlyList<string> Tables = new[] { "banners", "landing_pages", "page_revisions", "media_assets", "audit_trail" };

    public static bool Knows(string table) => Tables.Contains(table, StringComparer.OrdinalIgnoreCase);
}
