namespace Shop.Analytics.EventCollector;

public interface IClock
{
    DateTimeOffset UtcNow { get; }

    Task Delay(TimeSpan span, CancellationToken ct);
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public Task Delay(TimeSpan span, CancellationToken ct) => Task.Delay(span, ct);
}

public interface ICollectorLog
{
    void Info(string message);

    void Warn(string message, Exception? error = null);

    void Error(string message, Exception? error = null);
}

public sealed class ConsoleCollectorLog : ICollectorLog
{
    public void Info(string message) => Console.WriteLine($"info  {message}");

    public void Warn(string message, Exception? error = null) => Console.WriteLine($"warn  {message} {error?.Message}");

    public void Error(string message, Exception? error = null) => Console.Error.WriteLine($"error {message} {error}");
}

/// <summary>Doubles the wait after every failure, up to a ceiling.</summary>
public sealed class RetryPolicy(RetryOptions options, IClock clock, ICollectorLog log)
{
    public TimeSpan DelayFor(int attempt)
    {
        var millis = options.BaseDelayMs * Math.Pow(2, Math.Max(0, attempt - 1));
        return TimeSpan.FromMilliseconds(Math.Min(millis, options.MaxDelaySeconds * 1000.0));
    }

    public async Task<T> Run<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        Exception? last = null;
        for (var attempt = 1; attempt <= options.MaxAttempts; attempt++)
        {
            try
            {
                return await action(ct);
            }
            catch (Exception e) when (e is not OperationCanceledException && e is not PoisonMessageException)
            {
                last = e;
                log.Warn($"attempt {attempt} of {options.MaxAttempts} failed", e);
                if (attempt < options.MaxAttempts) await clock.Delay(DelayFor(attempt), ct);
            }
        }

        throw new RetriesExhaustedException(options.MaxAttempts, last!);
    }
}

public enum BreakerState
{
    Closed,
    Open,
    HalfOpen
}

/// <summary>Stops calling a failing dependency for a while instead of hammering it.</summary>
public sealed class CircuitBreaker(IClock clock, int failureThreshold = 3, int openForSeconds = 60)
{
    private int _failures;
    private DateTimeOffset _openedAt;

    public BreakerState State
    {
        get
        {
            if (_failures < failureThreshold) return BreakerState.Closed;
            return clock.UtcNow - _openedAt >= TimeSpan.FromSeconds(openForSeconds) ? BreakerState.HalfOpen : BreakerState.Open;
        }
    }

    public void EnsureCallable()
    {
        if (State == BreakerState.Open)
            throw new CircuitOpenException(TimeSpan.FromSeconds(openForSeconds) - (clock.UtcNow - _openedAt));
    }

    public void RecordSuccess() => _failures = 0;

    public void RecordFailure()
    {
        _failures++;
        if (_failures == failureThreshold) _openedAt = clock.UtcNow;
    }
}
