namespace Shop.Identity.UserDb;

/// <summary>Statements run by operators and scheduled jobs. They are kept here so the schema and its upkeep change together.</summary>
public static class UserDbMaintenance
{
    // Expired refresh tokens stay for a week after expiry so support can still explain a failed refresh.
    public const string PurgeExpiredTokens = """
        delete from refresh_tokens
        where expires_at < now() - interval '7 days'
        """;

    public const string PurgeUsedTokens = """
        delete from refresh_tokens
        where used and expires_at < now() - interval '1 day'
        """;

    public const string ErasePersonalData = """
        update users
        set email = 'erased+' || id || '@invalid.example', password_hash = '', deleted_at = coalesce(deleted_at, now())
        where id = @id
        """;

    public const string VacuumHint = "vacuum (analyze) refresh_tokens";

    public const string FindDuplicateEmails = """
        select lower(email), count(*)
        from users
        where deleted_at is null
        group by lower(email)
        having count(*) > 1
        """;

    public const string ActiveUserCount = "select count(*) from users where deleted_at is null";
}

public record IndexDefinition(string Table, string Name, string Columns, bool Unique);

public static class UserDbIndexes
{
    public static IReadOnlyList<IndexDefinition> Expected { get; } = new[]
    {
        new IndexDefinition("users", "ux_users_email", "lower(email)", true),
        new IndexDefinition("refresh_tokens", "ix_refresh_family", "family_id", false),
        new IndexDefinition("refresh_tokens", "ix_refresh_expiry", "expires_at", false),
        new IndexDefinition("profiles", "ix_profiles_locale", "locale", false),
    };

    public static string Describe(IndexDefinition index) =>
        $"{(index.Unique ? "unique " : "")}index {index.Name} on {index.Table} ({index.Columns})";
}

public record SchemaCheckResult(int Applied, int Latest, IReadOnlyList<string> MissingIndexes)
{
    public bool UpToDate => Applied == Latest && MissingIndexes.Count == 0;
}

public static class SchemaChecker
{
    public static SchemaCheckResult Check(int appliedVersion, IEnumerable<string> existingIndexNames)
    {
        var existing = existingIndexNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = UserDbIndexes.Expected.Where(i => !existing.Contains(i.Name)).Select(i => i.Name).ToList();
        return new SchemaCheckResult(appliedVersion, UserDb.CurrentVersion, missing);
    }
}
