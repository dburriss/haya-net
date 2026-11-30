namespace Shop.Billing.RefundService;

/// <summary>What the returns flow shows to the customer.</summary>
public record RefundView(string ChargeId, string Status, string? Message);

/// <summary>Row of the finance approval screen.</summary>
public record RefundSummary(string OrderId, string Amount, string Reason, int DaysWaiting);

/// <summary>Flat export for month-end.</summary>
public record RefundSnapshot(string RefundId, string ChargeId, string OrderId, long AmountCents, string Reason, string Status);

public static class RefundMapper
{
    public static RefundView ToView(RefundReceipt receipt) => new(receipt.ChargeId, receipt.Status.ToString(), MessageFor(receipt));

    public static RefundSummary ToSummary(PendingApproval item, DateTimeOffset now) =>
        new(item.OrderId, (item.AmountCents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), item.Reason, (int)(now - item.RequestedAt).TotalDays);

    public static RefundSnapshot ToSnapshot(RefundRow row) =>
        new(row.RefundId, row.ChargeId, row.OrderId, row.AmountCents, row.Reason, row.Status);

    public static RefundRow ToRow(RefundRequest request, string chargeId, string refundId, DateTimeOffset now) =>
        new(refundId, chargeId, request.OrderId, request.AmountCents, request.Reason, "provider_done", now);

    private static string? MessageFor(RefundReceipt receipt) => receipt.Status switch
    {
        RefundStatus.Refunded => "Your money is on its way back.",
        RefundStatus.PendingApproval => "We need to check this refund first.",
        _ => receipt.Reason
    };
}
