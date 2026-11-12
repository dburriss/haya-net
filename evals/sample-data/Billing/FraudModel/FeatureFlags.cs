namespace Shop.Billing.FraudModel;

public static class ModelFlags
{
    public const string ShadowMode = "shadow-mode";
    public const string LogPredictions = "log-predictions";
    public const string ApplyCalibration = "apply-calibration";
}

public class ModelFeatureSet(IReadOnlyDictionary<string, bool> flags)
{
    public bool IsOn(string flag) => flags.TryGetValue(flag, out var on) && on;
}
