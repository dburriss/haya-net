namespace Shop.Shipping.ShipmentApi;

/// <summary>Finds shipments that were booked but never became ready for collection.</summary>
public class StuckShipmentDetector(
    IShipmentReports reports, ShipmentOptions options, ShipmentEventOutbox outbox, TimeProvider clock)
{
    // Warehouse picks within a working day, so a booking that has sat for a day and a half is suspicious.
    public static readonly TimeSpan BookedTooLong = TimeSpan.FromHours(36);

    public async Task<int> Scan(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var threshold = options.Monitoring.BookedAlertHours > 0
            ? TimeSpan.FromHours(options.Monitoring.BookedAlertHours)
            : BookedTooLong;

        var stuck = await reports.StuckIn(ShipmentStatus.Booked, now - threshold, options.Monitoring.MaxAlertsPerScan, ct);
        foreach (var item in stuck)
            outbox.Add(new ShipmentStuck(item.Id, item.Status, now - item.CreatedAt, now));

        ShipmentTelemetry.StuckFound.Add(stuck.Count);
        return stuck.Count;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        var every = TimeSpan.FromMinutes(options.Monitoring.ScanEveryMinutes);
        using var timer = new PeriodicTimer(every);
        while (await timer.WaitForNextTickAsync(ct))
            await Scan(ct);
    }
}

public class ExceptionRetryPlanner(ShipmentOptions options)
{
    public bool ShouldRetry(ShipmentStatus status, int previousRetries) =>
        options.Flags.AutoRetryExceptions && status == ShipmentStatus.Exception && previousRetries < 2;
}
