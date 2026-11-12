using System.Text.Json;

namespace Shop.Billing.FraudCheck;

public record ScoreHttpCall(string Method, string Path, string Body, string Caller);

public record ScoreHttpReply(int Status, string Body);

public static class FraudEndpoints
{
    public const string ScorePath = "/score";
    public const string DecisionPath = "/decision";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<ScoreHttpReply> Dispatch(FraudCheck check, ScoreHttpCall call, DecisionPolicy policy)
    {
        if (call.Method != "POST") return new ScoreHttpReply(405, "{}");

        var request = JsonSerializer.Deserialize<FraudCheckRequest>(call.Body, Json);
        if (request is null || string.IsNullOrWhiteSpace(request.BasketId)) return new ScoreHttpReply(400, "{\"error\":\"basket_required\"}");

        var reply = await check.Handle(request);
        return call.Path switch
        {
            ScorePath => new ScoreHttpReply(200, JsonSerializer.Serialize(reply, Json)),
            DecisionPath => new ScoreHttpReply(200, JsonSerializer.Serialize(new { decision = policy.Decide(reply.Score).ToString().ToLowerInvariant(), score = reply.Score }, Json)),
            _ => new ScoreHttpReply(404, "{}")
        };
    }
}
