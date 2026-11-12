using System.Diagnostics.Metrics;

namespace Shop.Billing.RefundService;

public static class RefundMetrics
{
    private static readonly Meter Meter = new("Shop.Billing.RefundService");
    private static readonly Counter<long> Receipts = Meter.CreateCounter<long>("refunds.receipts");
    private static readonly Histogram<double> Amounts = Meter.CreateHistogram<double>("refunds.amount", unit: "EUR");

    public static void Observe(RefundReceipt receipt, long amountCents)
    {
        Receipts.Add(1, new KeyValuePair<string, object?>("status", receipt.Status.ToString()));
        if (receipt.Status == RefundStatus.Refunded) Amounts.Record(amountCents / 100.0);
    }
}
