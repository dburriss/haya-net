using System.Diagnostics.CodeAnalysis;

namespace Shop.Storefront.MobileBff;

public readonly record struct AppVersion(int Major, int Minor, int Patch) : IComparable<AppVersion>
{
    public static bool TryParse(string? text, [NotNullWhen(true)] out AppVersion? version)
    {
        version = null;
        var parts = (text ?? "").Split('.');
        if (parts.Length != 3) return false;
        if (!int.TryParse(parts[0], out var major) || !int.TryParse(parts[1], out var minor) || !int.TryParse(parts[2], out var patch)) return false;
        version = new AppVersion(major, minor, patch);
        return true;
    }

    public int CompareTo(AppVersion other) =>
        (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));

    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}

public enum VersionVerdict { Supported, UpgradeRecommended, UpgradeRequired }

/// <summary>Decides whether a calling app build may use the backend at all.</summary>
public class AppVersionGate(MobileBffOptions options)
{
    // Builds older than this still call endpoints that were removed with the 4.2 release.
    private static readonly AppVersion Floor = new(4, 2, 0);
    private static readonly AppVersion Recommended = new(4, 5, 0);

    public VersionVerdict Check(string? header)
    {
        if (!AppVersion.TryParse(header, out var version)) return VersionVerdict.UpgradeRequired;
        var configured = AppVersion.TryParse(options.MinimumAppVersion, out var fromConfig) ? fromConfig.Value : Floor;
        var minimum = configured.CompareTo(Floor) > 0 ? configured : Floor;
        if (version.Value.CompareTo(minimum) < 0) return VersionVerdict.UpgradeRequired;
        return version.Value.CompareTo(Recommended) < 0 ? VersionVerdict.UpgradeRecommended : VersionVerdict.Supported;
    }
}

public class DeviceInfo
{
    public string DeviceId { get; init; } = "";
    public string Platform { get; init; } = "ios";
    public string AppVersion { get; init; } = "";
    public string Locale { get; init; } = "nl-NL";
}
