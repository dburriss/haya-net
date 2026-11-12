using Npgsql;

namespace Shop.Billing.FraudCheck;

public record DecisionRow(string BasketId, double Score, string Decision, DateTimeOffset At);

public class DecisionStore(NpgsqlDataSource dataSource)
{
    private const string Insert = "insert into fraud_decisions (basket_id, score, decision, decided_at) values (@basket, @score, @decision, @at)";

    private const string Latest = """
        select basket_id, score, decision, decided_at from fraud_decisions
        where basket_id = @basket
        order by decided_at desc
        limit 1
        """;

    private const string ReviewQueue = "select basket_id from fraud_decisions where decision = 'review' and reviewed_at is null order by decided_at";

    public async Task Save(DecisionRow row)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("basket", row.BasketId));
        cmd.Parameters.Add(new NpgsqlParameter("score", row.Score));
        cmd.Parameters.Add(new NpgsqlParameter("decision", row.Decision));
        cmd.Parameters.Add(new NpgsqlParameter("at", row.At));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<DecisionRow?> LatestFor(string basketId)
    {
        var cmd = dataSource.CreateCommand(Latest);
        cmd.Parameters.Add(new NpgsqlParameter("basket", basketId));
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return new DecisionRow(reader.GetFieldValue<string>(0), reader.GetFieldValue<double>(1), reader.GetFieldValue<string>(2), reader.GetFieldValue<DateTimeOffset>(3));
    }

    public async Task<IReadOnlyList<string>> AwaitingReview()
    {
        var cmd = dataSource.CreateCommand(ReviewQueue);
        await using var reader = await cmd.ExecuteReaderAsync();
        var baskets = new List<string>();
        while (await reader.ReadAsync()) baskets.Add(reader.GetFieldValue<string>(0));
        return baskets;
    }
}
