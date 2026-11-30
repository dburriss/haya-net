using System.Collections.Concurrent;

namespace Shop.Billing.PaymentsApi;

/// <summary>Per-client token bucket in front of the payment endpoint.</summary>
public class TokenBucketLimiter(RateLimitOptions options)
{
    private readonly ConcurrentDictionary<string, Bucket> _buckets = new();

    public bool TryTake(string clientId, DateTimeOffset now)
    {
        var bucket = _buckets.GetOrAdd(clientId, _ => new Bucket(options.Burst, now));
        lock (bucket)
        {
            var elapsed = (now - bucket.LastRefill).TotalSeconds;
            bucket.Tokens = Math.Min(options.Burst, bucket.Tokens + elapsed * options.RefillPerSecond);
            bucket.LastRefill = now;
            if (bucket.Tokens < 1) return false;
            bucket.Tokens -= 1;
            return true;
        }
    }

    public int Tracked => _buckets.Count;

    private sealed class Bucket(double tokens, DateTimeOffset lastRefill)
    {
        public double Tokens { get; set; } = tokens;
        public DateTimeOffset LastRefill { get; set; } = lastRefill;
    }
}
