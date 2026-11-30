using System.Collections.Concurrent;

namespace Shop.Storefront.MobileBff;

/// <summary>Token bucket per device id. Tokens refill continuously up to the burst size.</summary>
public class DeviceRateLimiter(RateLimitOptions options)
{
    private sealed class Bucket
    {
        public double Tokens;
        public DateTimeOffset UpdatedAt;
    }

    private readonly ConcurrentDictionary<string, Bucket> _buckets = new();

    public bool TryAcquire(string deviceId, DateTimeOffset now)
    {
        var bucket = _buckets.GetOrAdd(deviceId, _ => new Bucket { Tokens = options.Burst, UpdatedAt = now });
        lock (bucket)
        {
            var refill = (now - bucket.UpdatedAt).TotalSeconds * options.RequestsPerMinute / 60.0;
            bucket.Tokens = Math.Min(options.Burst, bucket.Tokens + refill);
            bucket.UpdatedAt = now;
            if (bucket.Tokens < 1) return false;
            bucket.Tokens -= 1;
            return true;
        }
    }

    public TimeSpan RetryAfter => TimeSpan.FromSeconds(60.0 / options.RequestsPerMinute);
}

public class BackoffSchedule
{
    private static readonly TimeSpan Cap = TimeSpan.FromSeconds(30);

    // A 429 from upstream carries Retry-After; anything above half a minute is clamped.
    public TimeSpan FromRetryAfter(int? seconds, int attempt)
    {
        var asked = seconds is > 0 ? TimeSpan.FromSeconds(seconds.Value) : TimeSpan.FromSeconds(Math.Pow(2, attempt));
        return asked > Cap ? Cap : asked;
    }
}
