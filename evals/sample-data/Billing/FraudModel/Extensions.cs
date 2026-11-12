namespace Shop.Billing.FraudModel;

public static class ModelExtensions
{
    public static double Strongest(this Weights weights) => weights.ByFeature.Count == 0 ? 0 : weights.ByFeature.Values.Max();

    public static string StrongestName(this Weights weights) => weights.ByFeature.OrderByDescending(w => w.Value).First().Key;

    public static Dictionary<string, double> Only(this Dictionary<string, double> features, IEnumerable<string> names) =>
        features.Where(f => names.Contains(f.Key)).ToDictionary(f => f.Key, f => f.Value);
}
