using System.Diagnostics.Metrics;

namespace Shop.Billing.InvoiceWorker;

public static class InvoiceMetrics
{
    private static readonly Meter Meter = new("Shop.Billing.InvoiceWorker");
    private static readonly Counter<long> Issued = Meter.CreateCounter<long>("invoices.issued");
    private static readonly Counter<long> Waiting = Meter.CreateCounter<long>("invoices.waiting_for_capture");
    private static readonly Counter<long> Parked = Meter.CreateCounter<long>("invoices.dead_lettered");

    public static void Sent() => Issued.Add(1);

    public static void StillWaiting() => Waiting.Add(1);

    public static void DeadLettered() => Parked.Add(1);
}
