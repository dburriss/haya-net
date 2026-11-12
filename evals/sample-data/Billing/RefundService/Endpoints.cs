using System.Text.Json;

namespace Shop.Billing.RefundService;

public record RefundHttpCall(string Method, string Path, string Body, string? CallerRole = null);

public record RefundHttpReply(int Status, string Body);

public static class RefundEndpoints
{
    public const string RefundsPath = "/refunds";
    public const string ApprovalsPath = "/refunds/approvals";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<RefundHttpReply> Dispatch(RefundService service, RefundHttpCall call, ApprovalQueue approvals)
    {
        if (call.Method == "POST" && call.Path == RefundsPath)
        {
            var request = JsonSerializer.Deserialize<RefundRequest>(call.Body, Json);
            if (request is null) return new RefundHttpReply(400, "{\"error\":\"body_missing\"}");

            var receipt = await service.Refund(request);
            if (receipt.Status == RefundStatus.PendingApproval)
                approvals.Enqueue(new PendingApproval(receipt.ChargeId, request.OrderId, request.AmountCents, request.Reason, DateTimeOffset.UtcNow));

            return new RefundHttpReply(StatusFor(receipt.Status), JsonSerializer.Serialize(receipt, Json));
        }

        if (call.Method == "GET" && call.Path == ApprovalsPath)
        {
            if (call.CallerRole != "finance") return new RefundHttpReply(403, "{\"error\":\"finance_only\"}");
            return new RefundHttpReply(200, JsonSerializer.Serialize(approvals.Waiting(DateTimeOffset.UtcNow), Json));
        }

        return new RefundHttpReply(404, "{\"error\":\"not_found\"}");
    }

    private static int StatusFor(RefundStatus status) => status switch
    {
        RefundStatus.Refunded => 201,
        RefundStatus.PendingApproval => 202,
        _ => 422
    };
}
