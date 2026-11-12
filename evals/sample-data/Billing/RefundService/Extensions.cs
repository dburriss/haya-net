namespace Shop.Billing.RefundService;

public static class RefundExtensions
{
    public static bool IsFinal(this RefundReceipt receipt) => receipt.Status != RefundStatus.PendingApproval;

    public static bool MovedMoney(this RefundReceipt receipt) => receipt.Status == RefundStatus.Refunded;

    public static string Amount(this long cents) => (cents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    public static IEnumerable<RefundRow> Completed(this IEnumerable<RefundRow> rows) => rows.Where(r => r.Status == "completed");
}
