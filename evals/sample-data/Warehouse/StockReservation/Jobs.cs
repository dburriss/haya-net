namespace Shop.Warehouse.StockReservation;

/// <summary>Finds holds that outlived their expiry. Holds are given a grace period so a payment that is
/// about to complete does not lose its stock a moment too early.</summary>
public class HoldSweeper(IHoldStore holds, ReservationOptions options, TimeProvider clock, ReservationEventLog log)
{
    public static readonly TimeSpan DefaultGrace = TimeSpan.FromMinutes(2);

    public async Task<IReadOnlyList<HoldSnapshot>> FindStale(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var grace = options.Sweeper.GraceSeconds > 0 ? TimeSpan.FromSeconds(options.Sweeper.GraceSeconds) : DefaultGrace;

        var rows = await holds.ExpiredBefore(now - grace, options.Sweeper.BatchLimit, ct);
        var stale = rows.Select(r => HoldMapper.ToSnapshot(r, now)).ToList();

        if (options.Flags.PublishExpiryEvents)
        {
            foreach (var hold in stale)
                log.Add(new HoldExpired(hold.OrderId, hold.Sku, hold.Quantity));
        }

        return stale;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        var interval = TimeSpan.FromSeconds(options.Sweeper.IntervalSeconds);
        using var timer = new PeriodicTimer(interval);
        while (await timer.WaitForNextTickAsync(ct))
        {
            var stale = await FindStale(ct);
            ReservationTelemetry.Swept.Add(stale.Count);
        }
    }
}
