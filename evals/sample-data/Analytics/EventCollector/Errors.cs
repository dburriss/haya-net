namespace Shop.Analytics.EventCollector;

/// <summary>Base type for failures the collector raises on purpose.</summary>
public abstract class CollectorException(string message, Exception? inner = null) : Exception(message, inner)
{
    public abstract string Code { get; }
}

public sealed class WarehouseUnavailableException(string message, Exception? inner = null) : CollectorException(message, inner)
{
    public override string Code => "warehouse_unavailable";
}

public sealed class PoisonMessageException(string topic, long offset, string reason)
    : CollectorException($"Message {topic}@{offset} cannot be processed: {reason}")
{
    public string Topic { get; } = topic;

    public long Offset { get; } = offset;

    public override string Code => "poison_message";
}

public sealed class CircuitOpenException(TimeSpan retryIn) : CollectorException($"Circuit is open, retry in {retryIn.TotalSeconds:0}s")
{
    public TimeSpan RetryIn { get; } = retryIn;

    public override string Code => "circuit_open";
}

public sealed class RetriesExhaustedException(int attempts, Exception last)
    : CollectorException($"Gave up after {attempts} attempts: {last.Message}", last)
{
    public int Attempts { get; } = attempts;

    public override string Code => "retries_exhausted";
}
