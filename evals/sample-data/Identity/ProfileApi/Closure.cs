using Npgsql;

namespace Shop.Identity.ProfileApi;

public enum ClosureState
{
    Open,
    Scheduled,
    Erased,
}

public record ClosureRequest(string UserId, DateTimeOffset RequestedAt, DateTimeOffset EraseAfter);

public class ClosureScheduler
{
    // A closed account is kept this long so the customer can change their mind, then erased.
    public static readonly TimeSpan ErasureGrace = TimeSpan.FromDays(30);

    public ClosureRequest Schedule(string userId, DateTimeOffset now) => new(userId, now, now + ErasureGrace);

    public ClosureState StateOf(ClosureRequest? request, DateTimeOffset now) => request switch
    {
        null => ClosureState.Open,
        var r when now >= r.EraseAfter => ClosureState.Erased,
        _ => ClosureState.Scheduled,
    };

    public bool CanReactivate(ClosureRequest request, DateTimeOffset now) => now < request.EraseAfter;
}

public class ClosureRepository(NpgsqlDataSource dataSource)
{
    private const string Insert = "insert into closure_requests (user_id, requested_at, erase_after) values (@user, @requested, @erase) on conflict (user_id) do nothing";
    private const string Due = "select user_id from closure_requests where erase_after <= @now limit @take";
    private const string Cancel = "delete from closure_requests where user_id = @user";

    public async Task Save(ClosureRequest request)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("user", request.UserId));
        cmd.Parameters.Add(new NpgsqlParameter("requested", request.RequestedAt));
        cmd.Parameters.Add(new NpgsqlParameter("erase", request.EraseAfter));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<string>> DueForErasure(DateTimeOffset now, int take)
    {
        var cmd = dataSource.CreateCommand(Due);
        cmd.Parameters.Add(new NpgsqlParameter("now", now));
        cmd.Parameters.Add(new NpgsqlParameter("take", take));
        await using var reader = await cmd.ExecuteReaderAsync();
        var ids = new List<string>();
        while (await reader.ReadAsync()) ids.Add(reader.GetFieldValue<string>(0));
        return ids;
    }

    public async Task Remove(string userId)
    {
        var cmd = dataSource.CreateCommand(Cancel);
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        await cmd.ExecuteNonQueryAsync();
    }
}
