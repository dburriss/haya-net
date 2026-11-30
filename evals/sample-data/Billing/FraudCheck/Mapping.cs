namespace Shop.Billing.FraudCheck;

/// <summary>Public view: the score and what the checkout should do about it.</summary>
public record ScoreView(string BasketId, double Score, string Decision);

/// <summary>Row for the review screen.</summary>
public record ScoreSummary(string BasketId, string Score, DateTimeOffset At);

/// <summary>Flat row for the monthly model audit.</summary>
public record ScoreSnapshot(string BasketId, double Score, string Decision, string DecidedOn);

public static class ScoreMapper
{
    public static ScoreView ToView(string basketId, double score, DecisionPolicy policy) =>
        new(basketId, score, policy.Decide(score).ToString().ToLowerInvariant());

    public static ScoreSummary ToSummary(DecisionRow row) => new(row.BasketId, row.Score.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), row.At);

    public static ScoreSnapshot ToSnapshot(DecisionRow row) => new(row.BasketId, row.Score, row.Decision, row.At.ToString("yyyy-MM-dd"));

    public static DecisionRow ToRow(string basketId, double score, DecisionPolicy policy, DateTimeOffset now) =>
        new(basketId, score, policy.Decide(score).ToString().ToLowerInvariant(), now);
}
