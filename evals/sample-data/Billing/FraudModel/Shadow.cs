namespace Shop.Billing.FraudModel;

/// <summary>Runs a candidate weight set next to the active one and records how far apart they are.</summary>
public class ShadowComparer(ModelServingOptions options, ModelEventLog log)
{
    // Differences below this are noise and are not recorded.
    private const double MinDifference = 0.05;

    public double? Compare(Dictionary<string, double> features, double activeProbability, DateTimeOffset now)
    {
        if (options.ShadowVersion is null) return null;
        var candidate = WeightSets.ByVersion(options.ShadowVersion);
        if (candidate is null) return null;

        var z = candidate.Bias;
        foreach (var (name, weight) in candidate.ByFeature)
            if (features.TryGetValue(name, out var value)) z += weight * value;

        var diff = Math.Abs(Logistic.Of(z) - activeProbability);
        if (diff >= MinDifference) log.Add(new ShadowDiverged(options.ActiveVersion, options.ShadowVersion, diff, now));
        return diff;
    }
}
