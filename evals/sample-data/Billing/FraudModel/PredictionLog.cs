using Npgsql;

namespace Shop.Billing.FraudModel;

public record PredictionRow(string Version, double Probability, string FeaturesJson, DateTimeOffset At);

/// <summary>Sampled log of predictions used by the monthly drift report.</summary>
public class PredictionLog(NpgsqlDataSource dataSource, ModelServingOptions options)
{
    private const string Insert = "insert into prediction_log (version, probability, features, predicted_at) values (@version, @p, @features::jsonb, @at)";

    private const string Window = "select version, probability, features, predicted_at from prediction_log where predicted_at between @from and @to";

    private long _count;

    public bool ShouldLog() => Interlocked.Increment(ref _count) % options.LogEveryNth == 0;

    public async Task Append(PredictionRow row)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("version", row.Version));
        cmd.Parameters.Add(new NpgsqlParameter("p", row.Probability));
        cmd.Parameters.Add(new NpgsqlParameter("features", row.FeaturesJson));
        cmd.Parameters.Add(new NpgsqlParameter("at", row.At));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<PredictionRow>> Between(DateTimeOffset from, DateTimeOffset to)
    {
        var cmd = dataSource.CreateCommand(Window);
        cmd.Parameters.Add(new NpgsqlParameter("from", from));
        cmd.Parameters.Add(new NpgsqlParameter("to", to));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<PredictionRow>();
        while (await reader.ReadAsync())
            rows.Add(new PredictionRow(reader.GetFieldValue<string>(0), reader.GetFieldValue<double>(1), reader.GetFieldValue<string>(2), reader.GetFieldValue<DateTimeOffset>(3)));
        return rows;
    }
}
