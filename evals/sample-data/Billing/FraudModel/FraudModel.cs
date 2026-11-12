using Haya;

[assembly: Meta(
    AppName = "FraudModel",
    Description = "Machine learning model behind the fraud score",
    System = "Billing",
    Repository = "shop/fraudmodel",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "experimental",
    Tier = "2")]

namespace Shop.Billing.FraudModel;

[Responsibility(Description = "Predicts fraud risk")]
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
