namespace Shop.Identity.ProfileApi;

public record ProfileView(string UserId, string DisplayName, string Locale, bool MarketingOptIn, int Version);

public record UpdateResult(string Status, int? Version, IReadOnlyList<string> Problems)
{
    public static UpdateResult Saved(int version) => new("saved", version, Array.Empty<string>());

    public static UpdateResult Invalid(IReadOnlyList<string> problems) => new("invalid", null, problems);

    public static UpdateResult Conflict(int currentVersion) => new("conflict", currentVersion, Array.Empty<string>());

    public static UpdateResult NotFound() => new("not_found", null, Array.Empty<string>());
}

public class ProfileChangeLog
{
    private readonly List<string> _entries = new();

    public void Record(string userId, ProfileView before, ProfileUpdate after)
    {
        var changed = new List<string>();
        if (before.DisplayName != after.DisplayName) changed.Add("display name");
        if (before.Locale != after.Locale) changed.Add("locale");
        if (before.MarketingOptIn != after.MarketingOptIn) changed.Add("marketing opt-in");

        if (changed.Count > 0)
            _entries.Add($"{DateTimeOffset.UtcNow:O} {userId} changed {string.Join(", ", changed)}");
    }

    public IReadOnlyList<string> Entries => _entries;
}
