namespace Shop.Analytics.EventCollector;

/// <summary>The unit of work the loop repeats. Kept abstract so the loop can be exercised without Kafka.</summary>
public interface ICycleRunner
{
    Task<CollectionReport> RunAsync(CancellationToken ct);
}

/// <summary>Runs cycles forever, backing off while the warehouse is unhealthy.</summary>
public sealed class CollectorLoop(
    ICycleRunner runner,
    CollectorOptions options,
    IClock clock,
    ICollectorLog log,
    CollectorEventBus bus,
    CircuitBreaker breaker)
{
    public int ConsecutiveFailures { get; private set; }

    public async Task RunAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            var wait = await Step(stopping);
            try
            {
                await clock.Delay(wait, stopping);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task<TimeSpan> Step(CancellationToken stopping)
    {
        using var cycleBudget = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        cycleBudget.CancelAfter(options.CycleTimeout);
        try
        {
            breaker.EnsureCallable();
            var report = await runner.RunAsync(cycleBudget.Token);
            breaker.RecordSuccess();
            ConsecutiveFailures = 0;
            bus.Publish(new CycleCompleted(clock.UtcNow, report.Written, report.Parked));
            // A busy cycle is followed immediately by the next one; an empty one waits.
            return report.Written + report.Parked > 0 ? TimeSpan.Zero : options.PollInterval;
        }
        catch (CircuitOpenException open)
        {
            return open.RetryIn;
        }
        catch (Exception e) when (e is not OperationCanceledException || !stopping.IsCancellationRequested)
        {
            breaker.RecordFailure();
            ConsecutiveFailures++;
            log.Error("cycle failed", e);
            bus.Publish(new CircuitStateChanged(clock.UtcNow, breaker.State));
            return BackoffAfter(ConsecutiveFailures);
        }
    }

    // Wait grows with every failed cycle in a row and never exceeds five minutes.
    public static TimeSpan BackoffAfter(int failures) =>
        TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(failures, 10))));
}

/// <summary>Housekeeping that runs once an hour next to the loop.</summary>
public sealed class StaleOffsetSweeper(IClock clock, ICollectorLog log)
{
    private DateTimeOffset _lastSweep = DateTimeOffset.MinValue;

    public bool Due => clock.UtcNow - _lastSweep >= TimeSpan.FromHours(1);

    public int Sweep(IDictionary<string, DateTimeOffset> lastCommitByTopic)
    {
        var stale = lastCommitByTopic.Where(kv => clock.UtcNow - kv.Value > TimeSpan.FromHours(6)).Select(kv => kv.Key).ToList();
        foreach (var topic in stale)
            log.Warn($"no offset commit for {topic} in six hours");
        _lastSweep = clock.UtcNow;
        return stale.Count;
    }
}
