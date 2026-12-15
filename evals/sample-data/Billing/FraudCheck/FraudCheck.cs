using Grpc.Net.Client;
using Haya;

[assembly: App(
    Name = "FraudCheck",
    Description = "Scores orders for fraud risk",
    System = "Billing",
    Repository = "shop/fraudcheck",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "fraud", "payments" })]

namespace Shop.Billing.FraudCheck;

[Responsibility(Description = "Returns a fraud score for an order")]
public class FraudCheck(FraudModelClient fraudModel)
{
    private readonly FeatureBuilder _features = new();

    /// <summary>Entry point for POST /score, as called by the checkout flow.</summary>
    public async Task<FraudCheckReply> Handle(FraudCheckRequest request) =>
        new() { Score = await Score(new ScoredOrder(request.BasketId, request.AmountCents, DateTimeOffset.UtcNow)) };

    public async Task<double> Score(ScoredOrder order)
    {
        try
        {
            var reply = await fraudModel.Score(new FraudModelRequest { Features = _features.For(order) });
            return ScoreRules.Clamp(reply.Probability);
        }
        catch (Exception ex) when (ex is TimeoutException or HttpRequestException or InvalidOperationException)
        {
            // Checkout must not stall on the model: an unknown risk is reported as neither safe nor risky.
            return ScoreRules.WhenModelIsAway;
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "gRPC",
    DataDescription = "Score",
    Description = "Machine learning model behind the fraud score",
    Name = "FraudModel",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/fraudmodel",
    Owner = "Billing team")]
public class FraudModelClient(GrpcChannel channel)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMilliseconds(150);

    public Task<FraudModelReply> Score(FraudModelRequest request) =>
        channel.UnaryAsync<FraudModelRequest, FraudModelReply>("billing.FraudModel/Predict", request, Deadline);
}
