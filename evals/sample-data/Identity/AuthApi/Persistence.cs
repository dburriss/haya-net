using Npgsql;

namespace Shop.Identity.AuthApi;

public record LoginAuditRow(string UserId, string Device, string Country, string IpAddress, DateTimeOffset At, bool Succeeded);

/// <summary>Writes the sign-in audit trail. Kept apart from the account queries so it can move to its own schema.</summary>
public class LoginAuditRepository(NpgsqlDataSource dataSource)
{
    private const string InsertAudit = "insert into login_audit (user_id, device, country, ip_address, at, succeeded) values (@user, @device, @country, @ip, @at, @ok)";
    private const string LastSuccess = "select device, country, at from login_audit where user_id = @user and succeeded order by at desc limit 1";
    private const string RecentFailures = "select count(*) from login_audit where user_id = @user and not succeeded and at > @since";

    public async Task Append(LoginAuditRow row)
    {
        var cmd = dataSource.CreateCommand(InsertAudit);
        cmd.Parameters.Add(new NpgsqlParameter("user", row.UserId));
        cmd.Parameters.Add(new NpgsqlParameter("device", row.Device));
        cmd.Parameters.Add(new NpgsqlParameter("country", row.Country));
        cmd.Parameters.Add(new NpgsqlParameter("ip", row.IpAddress));
        cmd.Parameters.Add(new NpgsqlParameter("at", row.At));
        cmd.Parameters.Add(new NpgsqlParameter("ok", row.Succeeded));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<KnownSignIn?> LastSuccessful(string userId)
    {
        var cmd = dataSource.CreateCommand(LastSuccess);
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return new KnownSignIn(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<DateTimeOffset>(2));
    }

    public async Task<int> FailuresSince(string userId, DateTimeOffset since)
    {
        var cmd = dataSource.CreateCommand(RecentFailures);
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        cmd.Parameters.Add(new NpgsqlParameter("since", since));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
    }
}

public class PasswordHistoryRepository(NpgsqlDataSource dataSource)
{
    private const string Insert = "insert into password_history (user_id, password_hash, changed_at) values (@user, @hash, @at)";
    private const string Newest = "select password_hash from password_history where user_id = @user order by changed_at desc limit @take";

    public async Task Add(string userId, string hash, DateTimeOffset at)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        cmd.Parameters.Add(new NpgsqlParameter("hash", hash));
        cmd.Parameters.Add(new NpgsqlParameter("at", at));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<string>> NewestFirst(string userId)
    {
        var cmd = dataSource.CreateCommand(Newest);
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        cmd.Parameters.Add(new NpgsqlParameter("take", PasswordHistory.Depth));
        await using var reader = await cmd.ExecuteReaderAsync();
        var hashes = new List<string>();
        while (await reader.ReadAsync()) hashes.Add(reader.GetFieldValue<string>(0));
        return hashes;
    }
}

public class ResetTokenRepository(NpgsqlDataSource dataSource) : IResetTokenStore
{
    private const string Insert = "insert into reset_tokens (token_hash, user_id, expires_at, consumed) values (@hash, @user, @expires, false)";
    private const string ByHash = "select token_hash, user_id, expires_at, consumed from reset_tokens where token_hash = @hash";
    private const string Consume = "update reset_tokens set consumed = true where token_hash = @hash";
    private const string Outstanding = "select count(*) from reset_tokens where user_id = @user and not consumed and expires_at > @now";

    public async Task Save(ResetToken token)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("hash", token.Hash));
        cmd.Parameters.Add(new NpgsqlParameter("user", token.UserId));
        cmd.Parameters.Add(new NpgsqlParameter("expires", token.ExpiresAt));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<ResetToken?> Find(string hash)
    {
        var cmd = dataSource.CreateCommand(ByHash);
        cmd.Parameters.Add(new NpgsqlParameter("hash", hash));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return new ResetToken(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<DateTimeOffset>(2), reader.GetFieldValue<bool>(3));
    }

    async Task IResetTokenStore.Consume(string hash)
    {
        var cmd = dataSource.CreateCommand(Consume);
        cmd.Parameters.Add(new NpgsqlParameter("hash", hash));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> CountOutstanding(string userId, DateTimeOffset now)
    {
        var cmd = dataSource.CreateCommand(Outstanding);
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        cmd.Parameters.Add(new NpgsqlParameter("now", now));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
    }
}
