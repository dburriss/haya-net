namespace Shop.Billing.FraudCheck;

/// <summary>Stops calling the model for a while after repeated failures, so checkout does not wait on a dead service.</summary>
public class ModelBreaker(ModelOptions options)
{
    private int _failures;
    private DateTimeOffset? _openedAt;

    public bool IsOpen(DateTimeOffset now) =>
        _openedAt is { } opened && now - opened < TimeSpan.FromSeconds(options.BreakerOpenSeconds);

    public void Success()
    {
        _failures = 0;
        _openedAt = null;
    }

    public void Failure(DateTimeOffset now)
    {
        if (++_failures >= options.BreakerFailures) _openedAt = now;
    }

    public int Failures => _failures;
}
