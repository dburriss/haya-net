using Npgsql;

namespace Shop.Storefront.ContentCms;

public class PageRevisionRepository(NpgsqlDataSource dataSource)
{
    private const string Insert = """
        insert into page_revisions (slug, locale, number, title, body, author, created_at)
        values (@slug, @locale, @number, @title, @body, @author, @created_at)
        """;

    private const string ListForPage = """
        select id, slug, locale, number, title, body, author, created_at
        from page_revisions where slug = @slug and locale = @locale
        order by number desc
        """;

    private const string Prune = """
        delete from page_revisions
        where slug = @slug and locale = @locale and number <= (
            select max(number) - @keep from page_revisions where slug = @slug and locale = @locale)
        """;

    public async Task Save(PageRevision revision)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("slug", revision.Slug));
        cmd.Parameters.Add(new NpgsqlParameter("locale", revision.Locale));
        cmd.Parameters.Add(new NpgsqlParameter("number", revision.Number));
        cmd.Parameters.Add(new NpgsqlParameter("title", revision.Title));
        cmd.Parameters.Add(new NpgsqlParameter("body", revision.Body));
        cmd.Parameters.Add(new NpgsqlParameter("author", revision.Author));
        cmd.Parameters.Add(new NpgsqlParameter("created_at", revision.CreatedAt));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<PageRevision>> ForPage(string slug, string locale)
    {
        var cmd = dataSource.CreateCommand(ListForPage);
        cmd.Parameters.Add(new NpgsqlParameter("slug", slug));
        cmd.Parameters.Add(new NpgsqlParameter("locale", locale));

        var revisions = new List<PageRevision>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            revisions.Add(new PageRevision(
                reader.GetFieldValue<long>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2),
                reader.GetFieldValue<int>(3), reader.GetFieldValue<string>(4), reader.GetFieldValue<string>(5),
                reader.GetFieldValue<string>(6), reader.GetFieldValue<DateTimeOffset>(7)));
        }
        return revisions;
    }

    public async Task<int> PruneOld(string slug, string locale, int keep)
    {
        var cmd = dataSource.CreateCommand(Prune);
        cmd.Parameters.Add(new NpgsqlParameter("slug", slug));
        cmd.Parameters.Add(new NpgsqlParameter("locale", locale));
        cmd.Parameters.Add(new NpgsqlParameter("keep", keep));
        return await cmd.ExecuteNonQueryAsync();
    }
}

public record MediaAsset(string Id, string FileName, string ContentType, long Bytes, int Width, int Height, string StorageKey);

public class MediaAssetRepository(NpgsqlDataSource dataSource)
{
    private const string FindById = """
        select id, file_name, content_type, bytes, width, height, storage_key
        from media_assets where id = @id and deleted_at is null
        """;

    private const string SoftDelete = "update media_assets set deleted_at = now() where id = @id and deleted_at is null";

    public async Task<MediaAsset?> Find(string id)
    {
        var cmd = dataSource.CreateCommand(FindById);
        cmd.Parameters.Add(new NpgsqlParameter("id", id));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return new MediaAsset(
            reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2),
            reader.GetFieldValue<long>(3), reader.GetFieldValue<int>(4), reader.GetFieldValue<int>(5), reader.GetFieldValue<string>(6));
    }

    public async Task<bool> Remove(string id)
    {
        var cmd = dataSource.CreateCommand(SoftDelete);
        cmd.Parameters.Add(new NpgsqlParameter("id", id));
        return await cmd.ExecuteNonQueryAsync() == 1;
    }
}

public class AuditTrailRepository(NpgsqlDataSource dataSource)
{
    private const string Append = "insert into audit_trail (actor, action, subject, at) values (@actor, @action, @subject, @at)";
    private const string Expire = "delete from audit_trail where at < @cutoff";

    public async Task Record(string actor, string action, string subject, DateTimeOffset at)
    {
        var cmd = dataSource.CreateCommand(Append);
        cmd.Parameters.Add(new NpgsqlParameter("actor", actor));
        cmd.Parameters.Add(new NpgsqlParameter("action", action));
        cmd.Parameters.Add(new NpgsqlParameter("subject", subject));
        cmd.Parameters.Add(new NpgsqlParameter("at", at));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> ExpireOlderThan(DateTimeOffset cutoff)
    {
        var cmd = dataSource.CreateCommand(Expire);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", cutoff));
        return await cmd.ExecuteNonQueryAsync();
    }
}
