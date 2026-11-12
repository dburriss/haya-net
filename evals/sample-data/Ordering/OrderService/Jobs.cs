namespace Shop.Ordering.OrderService;

public record SweepReport(int Examined, int Dropped, TimeSpan Took);

/// <summary>Finds unpaid orders past the grace period; the caller cancels them.</summary>
public class UnpaidSweep(OrderQueries queries, UnpaidOrderPolicy policy, SweepOptions options, Func<DateTimeOffset> clock)
{
    public async Task<IReadOnlyList<string>> Candidates()
    {
        var cutoff = clock() - UnpaidOrderPolicy.PaymentGrace;
        return await queries.UnpaidSince(cutoff, options.BatchSize);
    }

    public TimeSpan Every => policy.Interval;
}

/// <summary>Runs a unit of work on a timer until cancelled; errors are counted, not thrown.</summary>
public class PeriodicRunner(TimeSpan interval)
{
    public int Failures { get; private set; }

    public async Task Run(Func<CancellationToken, Task> work, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(interval);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try { await work(ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { Failures++; }
        }
    }
}

/// <summary>Spreads work across hours so a burst of cancellations does not hit the warehouse at once.</summary>
public class SweepThrottle(int perMinute)
{
    private DateTimeOffset _windowStart = DateTimeOffset.MinValue;
    private int _count;

    public bool TryAcquire(DateTimeOffset now)
    {
        if (now - _windowStart >= TimeSpan.FromMinutes(1))
        {
            _windowStart = now;
            _count = 0;
        }
        return ++_count <= perMinute;
    }
}
