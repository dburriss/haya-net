using Haya;

[assembly: App(
    Name = "FraudModel",
    Description = "Machine learning model behind the fraud score",
    System = "Billing",
    Repository = "shop/fraudmodel",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "experimental",
    Tier = "2",
    Tags = new[] { "fraud", "ml" })]

namespace Shop.Billing.FraudModel;

[Responsibility(Description = "Predicts fraud risk", Tags = new[] { "ml" })]
public class FraudModel
{
    private readonly Weights _weights = Weights.Current;

    /// <summary>Entry point for the gRPC call.</summary>
    public Task<PredictReply> Predict(PredictRequest request) =>
        Task.FromResult(new PredictReply { Probability = Predict(request.Features) });

    public double Predict(Dictionary<string, double> features)
    {
        var z = _weights.Bias;
        foreach (var (name, weight) in _weights.ByFeature)
            if (features.TryGetValue(name, out var value)) z += weight * value;
        return Logistic.Of(z);
    }
}
