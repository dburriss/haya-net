namespace Shop.Billing.FraudModel;

public class PredictRequest
{
    public Dictionary<string, double> Features { get; init; } = new();
}

public class PredictReply
{
    public double Probability { get; init; }
}
