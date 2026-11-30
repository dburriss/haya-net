namespace Shop.Warehouse.PickingApp;

/// <summary>Closes pick lists that nobody has scanned on for a while so the picker's slot frees up.</summary>
public class IdleSessionJob(PickSessionStore sessions, PickingOptions options, PickEventTrail trail, TimeProvider clock)
{
    public int Sweep()
    {
        var closed = 0;
        foreach (var session in sessions.Idle())
        {
            if (sessions.Close(session.OrderId))
            {
                trail.Record(new LineShorted(session.OrderId, "*", "session idle", clock.GetUtcNow()));
                closed++;
            }
        }

        PickingTelemetry.IdleClosed.Add(closed);
        return closed;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        var every = TimeSpan.FromSeconds(options.Sessions.SweepEverySeconds);
        while (!ct.IsCancellationRequested)
        {
            Sweep();
            await Task.Delay(every, ct);
        }
    }
}
