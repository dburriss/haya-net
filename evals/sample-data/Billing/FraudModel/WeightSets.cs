namespace Shop.Billing.FraudModel;

/// <summary>Earlier fitted versions, served for the shadow comparison and for replaying old decisions.</summary>
public static class WeightSets
{
    public static readonly Weights V3 = new()
    {
        Bias = -3.9,
        ByFeature = new Dictionary<string, double>
        {
            ["amount_log"] = 0.5,
            ["night"] = 0.9,
            ["round_amount"] = 0.6
        }
    };

    public static readonly Weights V2 = new()
    {
        Bias = -3.5,
        ByFeature = new Dictionary<string, double>
        {
            ["amount_log"] = 0.4,
            ["night"] = 0.7
        }
    };

    public static Weights? ByVersion(string version) => version switch
    {
        "v4" => Weights.Current,
        "v3" => V3,
        "v2" => V2,
        _ => null
    };
}
