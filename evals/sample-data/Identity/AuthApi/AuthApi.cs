using Haya;
using Npgsql;

[assembly: App(
    Name = "AuthApi",
    Description = "Signs customers in",
    System = "Identity",
    Repository = "shop/authapi",
    Owner = "Identity team",
    Technology = "Keycloak",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "security", "pii", "customer-facing" })]

[assembly: Haya.System("Identity",
    Description = "Signs customers and staff in and holds their accounts",
    Owner = "Identity team")]

namespace Shop.Identity.AuthApi;

[Responsibility(Description = "Authenticates customers", Tags = new[] { "security" })]
public class AuthApi(UserDbClient users)
{
    private readonly LoginAttemptTracker _attempts = new();
    private readonly TokenIssuer _tokens = new();
    private readonly PasswordHasher _hasher = new();

    public async Task<SignInResponse> SignIn(SignInRequest request, DateTimeOffset now)
    {
        var email = EmailAddress.Normalise(request.Email);
        if (_attempts.IsLocked(email, now)) return SignInResponse.Failed("Too many attempts, try again later");

        var user = await users.FindByEmail(email);
        if (user is null || !_hasher.Verify(request.Password, user.PasswordHash))
        {
            _attempts.RecordFailure(email, now);
            return SignInResponse.Failed("Email or password is incorrect");
        }

        _attempts.Reset(email);
        var issued = _tokens.Issue(user.Id, now, Guid.NewGuid().ToString("N"));
        await users.StoreRefreshToken(issued.Stored);
        return SignInResponse.Issued(issued);
    }

    public async Task<SignInResponse> Refresh(RefreshRequest request, DateTimeOffset now)
    {
        var hash = TokenIssuer.Hash(request.RefreshToken);
        var stored = await users.FindRefreshToken(hash);
        if (stored is null || _tokens.IsExpired(stored, now)) return SignInResponse.Failed("Please sign in again");

        if (stored.Used)
        {
            // A refresh token presented a second time has been copied somewhere: end every session in its family.
            await users.RevokeFamily(stored.FamilyId);
            return SignInResponse.Failed("Please sign in again");
        }

        await users.MarkUsed(hash);
        var issued = _tokens.Issue(stored.UserId, now, stored.FamilyId);
        await users.StoreRefreshToken(issued.Stored);
        return SignInResponse.Issued(issued);
    }

    public async Task<string?> ChangePassword(string userId, string currentPassword, string newPassword)
    {
        var user = await users.FindById(userId);
        if (user is null || !_hasher.Verify(currentPassword, user.PasswordHash)) return "Current password is incorrect";

        var problems = PasswordPolicy.Check(newPassword, user.Email);
        if (problems.Count > 0) return problems[0];

        await users.SetPasswordHash(userId, _hasher.Hash(newPassword));
        return null;
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Read users",
    Description = "Store for customer accounts",
    Name = "UserDb",
    System = "Identity",
    Relationship = Relationship.Internal,
    Repository = "shop/userdb",
    Owner = "Identity team")]
public class UserDbClient(NpgsqlDataSource dataSource)
{
    private const string UserByEmail = "select id, email, password_hash from users where lower(email) = @email and deleted_at is null";
    private const string UserById = "select id, email, password_hash from users where id = @id and deleted_at is null";
    private const string InsertToken = "insert into refresh_tokens (token_hash, family_id, user_id, expires_at, used) values (@hash, @family, @user, @expires, false)";
    private const string TokenByHash = "select token_hash, family_id, user_id, expires_at, used from refresh_tokens where token_hash = @hash";
    private const string MarkTokenUsed = "update refresh_tokens set used = true where token_hash = @hash";
    private const string RevokeFamilyTokens = "delete from refresh_tokens where family_id = @family";
    private const string SetHash = "update users set password_hash = @hash where id = @id";

    public Task<UserRecord?> FindByEmail(string email) => QueryUser(UserByEmail, "email", email);

    public Task<UserRecord?> FindById(string userId) => QueryUser(UserById, "id", userId);

    public async Task StoreRefreshToken(StoredRefreshToken token)
    {
        var cmd = dataSource.CreateCommand(InsertToken);
        cmd.Parameters.Add(new NpgsqlParameter("hash", token.TokenHash));
        cmd.Parameters.Add(new NpgsqlParameter("family", token.FamilyId));
        cmd.Parameters.Add(new NpgsqlParameter("user", token.UserId));
        cmd.Parameters.Add(new NpgsqlParameter("expires", token.ExpiresAt));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<StoredRefreshToken?> FindRefreshToken(string hash)
    {
        var cmd = dataSource.CreateCommand(TokenByHash);
        cmd.Parameters.Add(new NpgsqlParameter("hash", hash));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new StoredRefreshToken(
            reader.GetFieldValue<string>(0),
            reader.GetFieldValue<string>(1),
            reader.GetFieldValue<string>(2),
            reader.GetFieldValue<DateTimeOffset>(3),
            reader.GetFieldValue<bool>(4));
    }

    public async Task MarkUsed(string hash)
    {
        var cmd = dataSource.CreateCommand(MarkTokenUsed);
        cmd.Parameters.Add(new NpgsqlParameter("hash", hash));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task RevokeFamily(string familyId)
    {
        var cmd = dataSource.CreateCommand(RevokeFamilyTokens);
        cmd.Parameters.Add(new NpgsqlParameter("family", familyId));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task SetPasswordHash(string userId, string hash)
    {
        var cmd = dataSource.CreateCommand(SetHash);
        cmd.Parameters.Add(new NpgsqlParameter("hash", hash));
        cmd.Parameters.Add(new NpgsqlParameter("id", userId));
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<UserRecord?> QueryUser(string sql, string parameter, string value)
    {
        var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.Add(new NpgsqlParameter(parameter, value));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new UserRecord(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2));
    }
}
