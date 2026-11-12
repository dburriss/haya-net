using System.Diagnostics.Metrics;

namespace Shop.Billing.LedgerService;

public static class LedgerMetrics
{
    private static readonly Meter Meter = new("Shop.Billing.LedgerService");
    private static readonly Counter<long> Posted = Meter.CreateCounter<long>("ledger.entries.posted");
    private static readonly Counter<long> Rejected = Meter.CreateCounter<long>("ledger.entries.rejected");
    private static readonly Counter<long> Replays = Meter.CreateCounter<long>("ledger.entries.replayed");

    public static void Observe(LedgerServiceReply reply)
    {
        if (reply.Duplicate) Replays.Add(1);
        else if (reply.Posted) Posted.Add(1);
        else Rejected.Add(1, new KeyValuePair<string, object?>("problem", reply.Problem?.Split(':')[0] ?? "unknown"));
    }
}
