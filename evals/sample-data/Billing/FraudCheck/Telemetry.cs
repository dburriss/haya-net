using System.Diagnostics.Metrics;

namespace Shop.Billing.FraudCheck;

public static class FraudMetrics
{
    private static readonly Meter Meter = new("Shop.Billing.FraudCheck");
    private static readonly Counter<long> Scored = Meter.CreateCounter<long>("fraud.scored");
    private static readonly Counter<long> Neutral = Meter.CreateCounter<long>("fraud.neutral_fallback");
    private static readonly Histogram<double> Scores = Meter.CreateHistogram<double>("fraud.score");

    public static void Observe(double score)
    {
        Scored.Add(1);
        Scores.Record(score);
        if (score == ScoreRules.WhenModelIsAway) Neutral.Add(1);
    }
}
