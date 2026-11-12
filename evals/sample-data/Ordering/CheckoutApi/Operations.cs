using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Ordering.CheckoutApi;

public enum ProbeState
{
    Up,
    Slow,
    Down
}

public record ProbeResult(string Name, ProbeState State, TimeSpan Elapsed);

/// <summary>Counts outcomes of the last checkouts so the probe can tell a bad payment provider from a bad day.</summary>
public class OutcomeTally(int capacity = 100)
{
    private readonly Queue<CheckoutStatus> _recent = new();

    public void Add(CheckoutStatus status)
    {
        _recent.Enqueue(status);
        while (_recent.Count > capacity) _recent.Dequeue();
    }

    public double Share(CheckoutStatus status) =>
        _recent.Count == 0 ? 0 : (double)_recent.Count(s => s == status) / _recent.Count;
}

public class DeclineRateProbe(OutcomeTally tally)
{
    public ProbeResult Check() =>
        tally.Share(CheckoutStatus.Declined) switch
        {
            > 0.6 => new ProbeResult("declines", ProbeState.Down, TimeSpan.Zero),
            > 0.3 => new ProbeResult("declines", ProbeState.Slow, TimeSpan.Zero),
            _ => new ProbeResult("declines", ProbeState.Up, TimeSpan.Zero)
        };
}

public static class CheckoutTelemetry
{
    public const string Name = "Shop.Ordering.Checkout";
    public static readonly ActivitySource Source = new(Name);
    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> Attempts = Meter.CreateCounter<long>("checkout.attempts");
    public static readonly Counter<long> Declines = Meter.CreateCounter<long>("checkout.declines");
    public static readonly Histogram<double> PaymentMs = Meter.CreateHistogram<double>("checkout.payment_ms");

    public static void Record(CheckoutResult result)
    {
        Attempts.Add(1, new KeyValuePair<string, object?>("status", result.Status.ToString()));
        if (result.Status == CheckoutStatus.Declined) Declines.Add(1);
    }
}

public class CheckoutException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
}

public class DuplicateSubmissionException(string basketId) : CheckoutException($"Checkout for {basketId} is already running", "duplicate_submission");

public class TokenExpiredException() : CheckoutException("The payment token has expired", "token_expired");

/// <summary>Backoff schedule used when talking to flaky downstream services.</summary>
public static class Backoff
{
    public static TimeSpan For(int attempt, TimeSpan baseDelay, double factor = 2.0) =>
        TimeSpan.FromMilliseconds(baseDelay.TotalMilliseconds * Math.Pow(factor, attempt - 1));

    public static IEnumerable<TimeSpan> Schedule(int attempts, TimeSpan baseDelay) =>
        Enumerable.Range(1, attempts).Select(a => For(a, baseDelay));
}

/// <summary>Domain events raised by a checkout; consumers sit outside this app.</summary>
public static class CheckoutEvents
{
    public record Started(string BasketId, long AmountCents, DateTimeOffset At);
    public record PaymentAuthorised(string BasketId, string Reference, DateTimeOffset At);
    public record Refused(string BasketId, string Reason, DateTimeOffset At);
}

/// <summary>Collects events during one checkout run so they can be handed on afterwards.</summary>
public class EventBuffer
{
    private readonly List<object> _events = new();

    public void Add(object evt) => _events.Add(evt);

    public IReadOnlyList<object> Drain()
    {
        var copy = _events.ToList();
        _events.Clear();
        return copy;
    }
}

public static class CurrencyGate
{
    public static bool Accepts(CheckoutOptions options, string currency) =>
        options.AcceptedCurrencies.Contains(currency, StringComparer.OrdinalIgnoreCase);
}

public static class CardFingerprint
{
    /// <summary>Stable short id for logs. Never log the token itself.</summary>
    [Obsolete("Tokens now carry their own fingerprint; use PaymentTokenInfo.Fingerprint.")]
    public static string Of(string token) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)))[..12];
}

public record PaymentTokenInfo(string Fingerprint, DateTimeOffset IssuedAt, string Brand)
{
    public static PaymentTokenInfo Parse(string token, DateTimeOffset issuedAt) =>
        new(token.Length > 12 ? token[^12..] : token, issuedAt, token.StartsWith("tok_amex", StringComparison.Ordinal) ? "amex" : "other");
}
