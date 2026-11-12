using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Shop.Identity.AuthApi;

public record UserRecord(string Id, string Email, string PasswordHash);

public record StoredRefreshToken(string TokenHash, string FamilyId, string UserId, DateTimeOffset ExpiresAt, bool Used);

public record IssuedTokens(string AccessToken, string RefreshToken, int ExpiresInSeconds, StoredRefreshToken Stored);

public class TokenIssuer
{
    // Access tokens are short-lived. The refresh token is what keeps a customer signed in between visits.
    public static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(14);

    public IssuedTokens Issue(string userId, DateTimeOffset now, string familyId)
    {
        var refresh = NewToken();
        var stored = new StoredRefreshToken(Hash(refresh), familyId, userId, now + RefreshLifetime, false);
        return new IssuedTokens(NewToken(), refresh, (int)AccessLifetime.TotalSeconds, stored);
    }

    public bool IsExpired(StoredRefreshToken token, DateTimeOffset now) => now >= token.ExpiresAt;

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}

public class PasswordHasher
{
    private const int Iterations = 600_000;
    private const int KeyLength = 32;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeyLength);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 3) return false;

        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, int.Parse(parts[0]), HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}

public class LoginAttemptTracker
{
    // Wrong passwords are counted per email address. Five inside the window lock the account for LockFor.
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan LockFor = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, List<DateTimeOffset>> _failures = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lockedUntil = new();

    public bool IsLocked(string email, DateTimeOffset now) =>
        _lockedUntil.TryGetValue(email, out var until) && now < until;

    public void RecordFailure(string email, DateTimeOffset now)
    {
        var failures = _failures.GetOrAdd(email, _ => new List<DateTimeOffset>());
        lock (failures)
        {
            failures.RemoveAll(t => now - t > Window);
            failures.Add(now);
            if (failures.Count >= MaxFailures) _lockedUntil[email] = now + LockFor;
        }
    }

    public void Reset(string email)
    {
        _failures.TryRemove(email, out _);
        _lockedUntil.TryRemove(email, out _);
    }
}
