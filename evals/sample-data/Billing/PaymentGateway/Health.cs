namespace Shop.Billing.PaymentGateway;

public record ProviderStatus(string Name, bool Up, TimeSpan Latency);

public class ProviderHealthTracker
{
    private readonly Dictionary<string, (bool Up, TimeSpan Latency)> _last = new();

    public void Record(string provider, bool up, TimeSpan latency) => _last[provider] = (up, latency);

    public IReadOnlyList<ProviderStatus> Snapshot() =>
        _last.Select(kv => new ProviderStatus(kv.Key, kv.Value.Up, kv.Value.Latency)).OrderBy(s => s.Name).ToList();

    // The gateway can still serve while one provider is down, as long as the other answers.
    public bool Healthy => _last.Values.Any(v => v.Up);
}
