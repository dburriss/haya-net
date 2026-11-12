namespace Shop.Billing.FraudModel;

public class Weights
{
    public double Bias { get; init; }
    public IReadOnlyDictionary<string, double> ByFeature { get; init; } = new Dictionary<string, double>();

    // Fitted offline on last quarter's chargebacks. Night time and round amounts are the strongest signals.
    public static Weights Current { get; } = new()
    {
        Bias = -4.2,
        ByFeature = new Dictionary<string, double>
        {
            ["amount_log"] = 0.55,
            ["night"] = 1.1,
            ["round_amount"] = 0.8
        }
    };
}

public static class Logistic
{
    public static double Of(double z) => 1.0 / (1.0 + Math.Exp(-z));
}
