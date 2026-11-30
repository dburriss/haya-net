using Microsoft.Extensions.Logging;

namespace Shop.Catalog.SearchIndexer;

public record DeadLetter(string Key, string? Value, string Reason, int Deliveries, DateTimeOffset At);

/// <summary>Counts failures per message; a message that keeps failing is parked instead of blocking the partition.</summary>
public class PoisonTracker(DeadLetterOptions options, TimeProvider clock, ILogger<PoisonTracker> log)
{
    private readonly Dictionary<string, int> _failures = new();
    private readonly List<DeadLetter> _parked = new();

    public bool Failed(string key, string? value, Exception error)
    {
        var count = _failures.GetValueOrDefault(key) + 1;
        _failures[key] = count;
        if (count < options.MaxDeliveries) return false;

        log.LogError(error, "Parking {Key} after {Count} deliveries on {Topic}", key, count, options.Topic);
        _parked.Add(new DeadLetter(key, value, error.Message, count, clock.GetUtcNow()));
        _failures.Remove(key);
        return true;
    }

    public void Succeeded(string key) => _failures.Remove(key);

    public IReadOnlyList<DeadLetter> Parked => _parked;
}
