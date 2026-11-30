using System.Collections.Concurrent;

namespace Shop.Billing.PaymentsApi;

/// <summary>Remembers the outcome per idempotency key so a retried request is answered, not charged again.</summary>
public class ReplayCache
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(24);
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, PaymentResult Result)> _seen = new();

    public PaymentResult? Find(string key, DateTimeOffset now)
    {
        if (!_seen.TryGetValue(key, out var entry)) return null;
        if (now - entry.At > Window)
        {
            _seen.TryRemove(key, out _);
            return null;
        }
        return entry.Result;
    }

    public void Store(string key, DateTimeOffset now, PaymentResult result) => _seen[key] = (now, result);
}
