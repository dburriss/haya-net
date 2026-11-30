namespace Shop.Billing.FraudCheck;

/// <summary>Rule-based scoring used before the model existed. Kept for the audit trail of old decisions.</summary>
public static class RuleBasedScorer
{
    [Obsolete("Replaced by the model in 2022; only the audit export still calls it.")]
    public static double Score(long amountCents, bool nightTime) =>
        Math.Min(0.9, (amountCents > 100_000 ? 0.4 : 0.1) + (nightTime ? 0.3 : 0.0));

    public static string Band(double score) => score switch
    {
        < 0.3 => "low",
        < 0.7 => "medium",
        _ => "high"
    };
}
