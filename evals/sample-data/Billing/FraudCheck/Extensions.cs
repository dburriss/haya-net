namespace Shop.Billing.FraudCheck;

public static class FraudExtensions
{
    public static bool IsNeutral(this double score) => score == ScoreRules.WhenModelIsAway;

    public static string AsPercent(this double score) => $"{Math.Round(score * 100):0}%";

    public static ScoredOrder At(this ScoredOrder order, DateTimeOffset at) => order with { At = at };

    public static IEnumerable<DecisionRow> HeldForReview(this IEnumerable<DecisionRow> rows) => rows.Where(r => r.Decision == "review");
}
