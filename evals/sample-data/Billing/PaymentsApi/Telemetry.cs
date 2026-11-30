using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Billing.PaymentsApi;

public static class PaymentTelemetry
{
    public const string MeterName = "Shop.Billing.PaymentsApi";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Requests = Meter.CreateCounter<long>("payments.requests");
    private static readonly Counter<long> Declines = Meter.CreateCounter<long>("payments.declines");
    private static readonly Histogram<double> AmountMajor = Meter.CreateHistogram<double>("payments.amount", unit: "EUR");

    public static readonly ActivitySource Source = new(MeterName);

    public static void Observe(PaymentResult result, long amountCents)
    {
        Requests.Add(1);
        AmountMajor.Record(amountCents / 100.0);
        if (!result.Authorised) Declines.Add(1, new KeyValuePair<string, object?>("code", result.FailureCode ?? "declined"));
    }
}
