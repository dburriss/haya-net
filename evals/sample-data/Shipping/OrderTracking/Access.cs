namespace Shop.Shipping.OrderTracking;

/// <summary>Stops people guessing other customers' orders: tracking needs the delivery postal code as well.</summary>
public class TrackingAccessGuard(TrackingOptions options, TimeProvider clock)
{
    public const int DefaultMaxGuesses = 3;
    public static readonly TimeSpan DefaultLockout = TimeSpan.FromHours(1);

    private readonly Dictionary<string, (int Misses, DateTimeOffset LockedUntil)> _state = new();

    public void Verify(string orderId, string givenPostalCode, string actualPostalCode)
    {
        var now = clock.GetUtcNow();
        if (_state.TryGetValue(orderId, out var current) && current.LockedUntil > now)
            throw new TrackingLockedException(orderId, current.LockedUntil);

        if (Matches(givenPostalCode, actualPostalCode))
        {
            _state.Remove(orderId);
            return;
        }

        var misses = current.Misses + 1;
        var max = options.Access.MaxWrongGuesses > 0 ? options.Access.MaxWrongGuesses : DefaultMaxGuesses;
        var lockout = options.Access.LockoutMinutes > 0 ? TimeSpan.FromMinutes(options.Access.LockoutMinutes) : DefaultLockout;
        _state[orderId] = misses >= max ? (0, now + lockout) : (misses, default);
        throw new PostalCodeMismatchException();
    }

    private bool Matches(string given, string actual)
    {
        var chars = options.Access.PostalCodeChars;
        string Key(string value) => new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        var a = Key(given);
        var b = Key(actual);
        return a.Length >= chars && b.Length >= chars && a[..chars] == b[..chars];
    }
}
