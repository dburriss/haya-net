namespace Shop.Notifications.EmailGateway;

public enum BounceKind
{
    Hard,
    Soft,
    Complaint
}

public record BounceEvent(string Address, BounceKind Kind, DateTimeOffset At);

/// <summary>Decides when a bouncing address stops receiving mail. Hard bounces and complaints suppress at once.</summary>
public class BounceTracker(EmailOptions options)
{
    // Mailboxes that are full or briefly down answer with soft bounces; three in a week is treated as abandoned.
    public const int SoftBounceLimit = 3;
    public static readonly TimeSpan SoftWindow = TimeSpan.FromDays(7);

    private readonly Dictionary<string, List<DateTimeOffset>> _soft = new(StringComparer.OrdinalIgnoreCase);

    public bool ShouldSuppress(BounceEvent bounce)
    {
        if (bounce.Kind is BounceKind.Hard or BounceKind.Complaint) return true;

        var limit = options.Bounces.SoftBounceLimit > 0 ? options.Bounces.SoftBounceLimit : SoftBounceLimit;
        var window = options.Bounces.WindowDays > 0 ? TimeSpan.FromDays(options.Bounces.WindowDays) : SoftWindow;

        if (!_soft.TryGetValue(bounce.Address, out var times))
            _soft[bounce.Address] = times = new List<DateTimeOffset>();

        times.Add(bounce.At);
        times.RemoveAll(t => bounce.At - t > window);
        return times.Count >= limit;
    }
}

public static class BounceFeedParser
{
    public static BounceEvent Parse(string line)
    {
        var parts = line.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 3 || !DateTimeOffset.TryParse(parts[2], out var at))
            throw new BounceFeedException($"Cannot read bounce line '{line}'");

        var kind = parts[1].ToLowerInvariant() switch
        {
            "bounce" => BounceKind.Hard,
            "deferred" or "soft" => BounceKind.Soft,
            "spamreport" => BounceKind.Complaint,
            _ => throw new BounceFeedException($"Unknown bounce type '{parts[1]}'")
        };
        return new BounceEvent(parts[0], kind, at);
    }
}
