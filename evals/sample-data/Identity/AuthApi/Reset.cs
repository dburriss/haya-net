using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Shop.Identity.AuthApi;

public record ResetToken(string Hash, string UserId, DateTimeOffset ExpiresAt, bool Consumed);

public interface IResetTokenStore
{
    Task Save(ResetToken token);
    Task<ResetToken?> Find(string hash);
    Task Consume(string hash);
    Task<int> CountOutstanding(string userId, DateTimeOffset now);
}

public interface IMailOutbox
{
    Task Enqueue(string toAddress, string subject, string body);
}

/// <summary>Decides whether another reset email may be sent to an address.</summary>
public class ResetThrottle
{
    // Gap between two reset emails to the same address. Shorter than the link lifetime on purpose.
    public static readonly TimeSpan MinimumGap = TimeSpan.FromSeconds(90);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastSent = new();

    public TimeSpan? RetryAfter(string email, DateTimeOffset now)
    {
        if (!_lastSent.TryGetValue(email, out var last)) return null;
        var remaining = last + MinimumGap - now;
        return remaining > TimeSpan.Zero ? remaining : null;
    }

    public void Sent(string email, DateTimeOffset now) => _lastSent[email] = now;
}

/// <summary>Remembers the hashes of earlier passwords so they cannot be picked again.</summary>
public class PasswordHistory
{
    // How many earlier passwords are compared against a new one.
    public const int Depth = 5;

    public static IReadOnlyList<string> Recent(IEnumerable<string> hashesNewestFirst) =>
        hashesNewestFirst.Take(Depth).ToList();

    public static bool Reuses(string candidate, IEnumerable<string> hashesNewestFirst, PasswordHasher hasher) =>
        Recent(hashesNewestFirst).Any(h => hasher.Verify(candidate, h));
}

public class PasswordResetService(IResetTokenStore store, IMailOutbox mail, ResetThrottle throttle, AuthOptions options)
{
    public async Task Request(string userId, string email, DateTimeOffset now)
    {
        var normalised = EmailAddress.Normalise(email);
        var wait = throttle.RetryAfter(normalised, now);
        if (wait is not null) throw new ResetThrottledException(wait.Value);

        if (await store.CountOutstanding(userId, now) >= options.PasswordReset.MaxOutstandingLinks) return;

        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var lifetime = TimeSpan.FromMinutes(options.PasswordReset.LinkLifetimeMinutes);
        await store.Save(new ResetToken(HashOf(raw), userId, now + lifetime, false));
        await mail.Enqueue(normalised, "Reset your password", string.Format(options.PasswordReset.LinkTemplate, raw));
        throttle.Sent(normalised, now);
    }

    public async Task<string?> Redeem(string rawToken, DateTimeOffset now)
    {
        var token = await store.Find(HashOf(rawToken));
        if (token is null || token.Consumed || now >= token.ExpiresAt) return null;

        await store.Consume(token.Hash);
        return token.UserId;
    }

    private static string HashOf(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
}

public class MemoryResetTokenStore : IResetTokenStore
{
    private readonly ConcurrentDictionary<string, ResetToken> _tokens = new();

    public Task Save(ResetToken token)
    {
        _tokens[token.Hash] = token;
        return Task.CompletedTask;
    }

    public Task<ResetToken?> Find(string hash) => Task.FromResult(_tokens.GetValueOrDefault(hash));

    public Task Consume(string hash)
    {
        if (_tokens.TryGetValue(hash, out var token)) _tokens[hash] = token with { Consumed = true };
        return Task.CompletedTask;
    }

    public Task<int> CountOutstanding(string userId, DateTimeOffset now) =>
        Task.FromResult(_tokens.Values.Count(t => t.UserId == userId && !t.Consumed && t.ExpiresAt > now));
}
