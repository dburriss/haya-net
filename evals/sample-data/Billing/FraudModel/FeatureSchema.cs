namespace Shop.Billing.FraudModel;

/// <summary>Rejects requests the model was never trained for.</summary>
public class FeatureSchema(ModelServingOptions options)
{
    public IReadOnlySet<string> Known { get; } = new HashSet<string> { "amount_log", "night", "round_amount" };

    public string? Check(IReadOnlyDictionary<string, double> features)
    {
        if (features.Count == 0) return "no_features";
        if (features.Count > options.MaxFeatures) return "too_many_features";

        var odd = features.FirstOrDefault(f => double.IsNaN(f.Value) || double.IsInfinity(f.Value));
        if (odd.Key is not null) return $"bad_value:{odd.Key}";

        // Unknown names are ignored by the model, but a request made only of unknown names is a caller bug.
        return features.Keys.Any(Known.Contains) ? null : "no_known_features";
    }
}
