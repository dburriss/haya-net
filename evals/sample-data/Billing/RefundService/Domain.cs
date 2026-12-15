namespace Shop.Billing.RefundService;

public enum RefundStatus
{
    Refunded,
    PendingApproval,
    Rejected
}

public record RefundReceipt(RefundStatus Status, string ChargeId, string? RefundId, string? Reason)
{
    public static RefundReceipt Done(string chargeId, string refundId) => new(RefundStatus.Refunded, chargeId, refundId, null);
    public static RefundReceipt WaitingForApproval(string chargeId) => new(RefundStatus.PendingApproval, chargeId, null, null);
    public static RefundReceipt Rejected(string chargeId, string reason) => new(RefundStatus.Rejected, chargeId, null, reason);
}

public static class ChargeIds
{
    public static string ForOrder(string orderId) => $"stripe:ch_{orderId}";

    public static PaymentRef RefFor(string orderId) => PaymentRef.ForOrder(PaymentRef.DefaultNetwork, orderId);
}
