namespace Shop.Storefront.WebShop;

/// <summary>Runs an upstream call again after transient failures, waiting longer each time.</summary>
public class RetryRunner(RetryOptions options)
{
    public TimeSpan DelayBefore(int attempt)
    {
        var millis = options.InitialDelayMs * Math.Pow(2, attempt - 1);
        return TimeSpan.FromMilliseconds(Math.Min(millis, options.MaxDelayMs));
    }

    public async Task<T> Run<T>(Func<Task<T>> call, Func<TimeSpan, Task> wait)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await call();
            }
            catch (HttpRequestException) when (attempt < options.MaxAttempts)
            {
                await wait(DelayBefore(attempt));
            }
        }
    }
}

public class CircuitState
{
    private int _failures;
    private DateTimeOffset _openedAt;

    public const int FailureThreshold = 5;
    public static readonly TimeSpan CoolDown = TimeSpan.FromSeconds(30);

    public bool AllowsCall(DateTimeOffset now) => _failures < FailureThreshold || now - _openedAt >= CoolDown;

    public void RecordFailure(DateTimeOffset now)
    {
        if (++_failures >= FailureThreshold) _openedAt = now;
    }

    public void RecordSuccess() => _failures = 0;
}

public class PriceRefreshJob(RetryRunner retry, Func<string, Task<long>> fetchPrice)
{
    private readonly List<string> _failed = new();

    public IReadOnlyList<string> Failed => _failed;

    public async Task<IReadOnlyDictionary<string, long>> Refresh(IEnumerable<string> skus)
    {
        var prices = new Dictionary<string, long>();
        foreach (var sku in skus)
        {
            try
            {
                prices[sku] = await retry.Run(() => fetchPrice(sku), delay => Task.Delay(delay));
            }
            catch (HttpRequestException)
            {
                _failed.Add(sku);
            }
        }
        return prices;
    }
}

public class SessionSweeper(Func<IEnumerable<(string Key, SessionState State)>> snapshot, Action<string> evict)
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private readonly SessionPolicy _policy = new();

    public int Sweep(DateTimeOffset now)
    {
        var removed = 0;
        foreach (var (key, state) in snapshot().ToList())
        {
            if (!_policy.IsExpired(state, now)) continue;
            evict(key);
            removed++;
        }
        return removed;
    }

    public async Task RunLoop(Func<DateTimeOffset> clock, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(ct)) Sweep(clock());
    }
}
