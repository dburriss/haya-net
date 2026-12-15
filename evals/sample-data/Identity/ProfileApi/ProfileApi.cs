using Haya;
using Npgsql;

[assembly: App(
    Name = "ProfileApi",
    Description = "Customer profiles and preferences",
    System = "Identity",
    Repository = "shop/profileapi",
    Owner = "Identity team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "pii", "gdpr", "customer-facing" })]

namespace Shop.Identity.ProfileApi;

[Responsibility(Description = "Serves and updates profiles")]
public class ProfileApi(UserDbClient users)
{
    private readonly ProfileChangeLog _log = new();

    public Task<ProfileView?> Get(string userId) => users.LoadProfile(userId);

    public async Task<UpdateResult> Update(string userId, ProfileUpdate update)
    {
        var problems = ProfileRules.Validate(update);
        if (problems.Count > 0) return UpdateResult.Invalid(problems);

        var current = await users.LoadProfile(userId);
        if (current is null) return UpdateResult.NotFound();

        // Optimistic concurrency: a save built on an older version is refused, and the caller reloads.
        if (current.Version != update.ExpectedVersion) return UpdateResult.Conflict(current.Version);

        var normalised = update with { DisplayName = update.DisplayName.Trim() };
        var saved = await users.SaveProfile(userId, normalised, current.Version);
        if (!saved) return UpdateResult.Conflict(current.Version);

        _log.Record(userId, current, normalised);
        return UpdateResult.Saved(current.Version + 1);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Read profiles",
    Description = "Store for customer accounts",
    Name = "UserDb",
    System = "Identity",
    Relationship = Relationship.Internal,
    Repository = "shop/userdb",
    Owner = "Identity team")]
public class UserDbClient(NpgsqlDataSource dataSource)
{
    private const string LoadSql = "select user_id, display_name, locale, marketing_opt_in, version from profiles where user_id = @id";

    private const string SaveSql = """
        update profiles set display_name = @name, locale = @locale, marketing_opt_in = @optIn, version = version + 1
        where user_id = @id and version = @expected
        """;

    public async Task<ProfileView?> LoadProfile(string userId)
    {
        var cmd = dataSource.CreateCommand(LoadSql);
        cmd.Parameters.Add(new NpgsqlParameter("id", userId));

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new ProfileView(
            reader.GetFieldValue<string>(0),
            reader.GetFieldValue<string>(1),
            reader.GetFieldValue<string>(2),
            reader.GetFieldValue<bool>(3),
            reader.GetFieldValue<int>(4));
    }

    public async Task<bool> SaveProfile(string userId, ProfileUpdate update, int expectedVersion)
    {
        var cmd = dataSource.CreateCommand(SaveSql);
        cmd.Parameters.Add(new NpgsqlParameter("id", userId));
        cmd.Parameters.Add(new NpgsqlParameter("name", update.DisplayName));
        cmd.Parameters.Add(new NpgsqlParameter("locale", update.Locale));
        cmd.Parameters.Add(new NpgsqlParameter("optIn", update.MarketingOptIn));
        cmd.Parameters.Add(new NpgsqlParameter("expected", expectedVersion));
        return await cmd.ExecuteNonQueryAsync() == 1;
    }
}
