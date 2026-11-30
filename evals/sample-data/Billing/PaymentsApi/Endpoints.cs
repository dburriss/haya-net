using System.Text.Json;

namespace Shop.Billing.PaymentsApi;

public record HttpCall(string Method, string Path, string Body, IReadOnlyDictionary<string, string> Headers, string ClientId = "anonymous");

public record HttpReply(int Status, string Body)
{
    public static HttpReply Json<T>(int status, T payload) => new(status, JsonSerializer.Serialize(payload, JsonDefaults.Web));
}

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web) { WriteIndented = false };
}

/// <summary>Routing table for the HTTP surface. The host maps each entry onto its own pipeline.</summary>
public static class PaymentsEndpoints
{
    public const string PaymentsPath = "/payments";
    public const string PaymentByIdPath = "/payments/{id}";
    public const string HealthPath = "/healthz";

    public static async Task<HttpReply> Dispatch(PaymentsApi api, HttpCall call, TokenBucketLimiter limiter, PaymentsHealthCheck health)
    {
        if (call.Path == HealthPath)
        {
            var report = await health.Check();
            return HttpReply.Json(report.Healthy ? 200 : 503, report);
        }

        if (!limiter.TryTake(call.ClientId, DateTimeOffset.UtcNow))
            return HttpReply.Json(429, new ProblemBody("rate_limited", "Too many payment requests, slow down."));

        if (call.Method == "POST" && call.Path == PaymentsPath)
        {
            var request = JsonSerializer.Deserialize<PaymentRequest>(call.Body, JsonDefaults.Web);
            if (request is null) return HttpReply.Json(400, new ProblemBody("body_missing", "A JSON body is required."));

            var result = await api.Handle(request);
            return HttpReply.Json(StatusFor(result), result);
        }

        return HttpReply.Json(404, new ProblemBody("not_found", $"No route for {call.Method} {call.Path}"));
    }

    private static int StatusFor(PaymentResult result)
    {
        if (result.Authorised) return 201;
        return result.FailureCode switch
        {
            "gateway_error" => 502,
            "authentication_required" => 402,
            "token_missing" or "amount_too_small" or "amount_too_large" => 422,
            _ => 402
        };
    }
}

public record ProblemBody(string Code, string Detail);
