namespace Shop.Billing.FraudModel;

/// <summary>Plain linear score from before the logistic model. Still referenced by an old notebook export.</summary>
public static class LinearScorer
{
    [Obsolete("Superseded by the logistic model; kept for comparison runs.")]
    public static double Score(IReadOnlyDictionary<string, double> features, Weights weights) =>
        Math.Clamp(weights.Bias + weights.ByFeature.Sum(w => features.TryGetValue(w.Key, out var v) ? v * w.Value : 0), 0, 1);

    public static string Describe(Weights weights) => $"{weights.ByFeature.Count} weights, bias {weights.Bias:0.0}";
}
