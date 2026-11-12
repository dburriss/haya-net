using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Identity.ProfileApi;

/// <summary>Short-lived copy of profiles to take reads off the database.</summary>
public class ProfileCache(Func<DateTimeOffset> clock, CacheOptions options)
{
    private readonly ConcurrentDictionary<string, (ProfileView View, DateTimeOffset At)> _items = new();

    public ProfileView? Get(string userId)
    {
        if (!_items.TryGetValue(userId, out var hit)) return null;
        if ((clock() - hit.At).TotalSeconds > options.ProfileSeconds) return null;
        return hit.View;
    }

    public void Put(ProfileView view) => _items[view.UserId] = (view, clock());

    public void Invalidate(string userId) => _items.TryRemove(userId, out _);
}

public static class ProfileTelemetry
{
    public static readonly Meter Meter = new("Shop.Identity.ProfileApi", "1.0");
    public static readonly Counter<long> Updates = Meter.CreateCounter<long>("profile.updates");
    public static readonly Counter<long> Conflicts = Meter.CreateCounter<long>("profile.conflicts");
    public static readonly ActivitySource Source = new("Shop.Identity.ProfileApi");

    public static void Count(UpdateResult result)
    {
        if (result.Status == "conflict") Conflicts.Add(1);
        else if (result.Status == "saved") Updates.Add(1);
    }
}

public interface IProfileHealthProbe
{
    string Name { get; }
    Task<bool> IsHealthy();
}

public class CacheHealthProbe(ProfileCache cache) : IProfileHealthProbe
{
    public string Name => "profile-cache";

    public Task<bool> IsHealthy()
    {
        cache.Put(new ProfileView("probe", "Probe", "en-GB", false, 0));
        var ok = cache.Get("probe") is not null;
        cache.Invalidate("probe");
        return Task.FromResult(ok);
    }
}

public record ProfileChanged(string UserId, int Version, DateTimeOffset At);

public record AddressAdded(string UserId, string AddressId, DateTimeOffset At);

public record AccountClosureScheduled(string UserId, DateTimeOffset EraseAfter);

public static class DisplayNames
{
    public static string Initials(string displayName) =>
        string.Concat(displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));

    public static string Collapse(string raw) => string.Join(' ', raw.Split(' ', StringSplitOptions.RemoveEmptyEntries));
}

public static class LocaleExtensions
{
    public static string Language(this string locale) => locale.Split('-')[0].ToLowerInvariant();

    public static bool IsDutch(this string locale) => locale.Language() == "nl";
}

/// <summary>Old export format kept for the finance team's spreadsheet.</summary>
[Obsolete("Use ProfileExport.ToJson; the CSV feed is switched off after the finance migration.")]
public static class LegacyCsvExport
{
    public static string Row(ProfileView view) => $"{view.UserId};{view.DisplayName};{view.Locale};{(view.MarketingOptIn ? 1 : 0)}";
}

public static class ProfileExport
{
    public static string ToJson(ProfileView view) =>
        System.Text.Json.JsonSerializer.Serialize(new { id = view.UserId, name = view.DisplayName, locale = view.Locale, marketing = view.MarketingOptIn });
}
