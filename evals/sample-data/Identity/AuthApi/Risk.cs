namespace Shop.Identity.AuthApi;

public enum RiskLevel
{
    Low,
    Elevated,
    High,
}

public record SignInContext(string UserId, string Device, string Country, string IpAddress, DateTimeOffset At);

public record KnownSignIn(string Device, string Country, DateTimeOffset At);

/// <summary>Scores a sign-in against the previous one to decide whether to ask for a second factor.</summary>
public class RiskScorer
{
    // A country change faster than this cannot be a person travelling.
    public static readonly TimeSpan ImpossibleTravelWindow = TimeSpan.FromHours(3);
    private const int NewDevicePoints = 1;
    private const int NewCountryPoints = 2;
    private const int TravelPoints = 4;

    public RiskLevel Score(SignInContext current, KnownSignIn? previous)
    {
        if (previous is null) return RiskLevel.Low;

        var points = 0;
        if (!string.Equals(previous.Device, current.Device, StringComparison.Ordinal)) points += NewDevicePoints;
        if (!string.Equals(previous.Country, current.Country, StringComparison.OrdinalIgnoreCase))
        {
            points += NewCountryPoints;
            if (current.At - previous.At < ImpossibleTravelWindow) points += TravelPoints;
        }

        return points switch
        {
            >= TravelPoints => RiskLevel.High,
            >= NewCountryPoints => RiskLevel.Elevated,
            _ => RiskLevel.Low,
        };
    }
}

public class StepUpPolicy(FeatureFlags flags)
{
    public bool Required(RiskLevel level, int recentFailures, LockoutOptions lockout)
    {
        if (!flags.StepUpEnabled) return false;
        return level == RiskLevel.High || recentFailures >= lockout.StepUpAfterFailures;
    }
}

public static class IpAddressRules
{
    private static readonly string[] InternalPrefixes = { "10.", "192.168.", "172.16." };

    public static bool IsInternal(string ip) => InternalPrefixes.Any(p => ip.StartsWith(p, StringComparison.Ordinal));

    public static string Mask(string ip)
    {
        var parts = ip.Split('.');
        return parts.Length == 4 ? $"{parts[0]}.{parts[1]}.x.x" : "unknown";
    }
}
