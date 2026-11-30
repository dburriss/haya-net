using System.Text.Json;

namespace Shop.Identity.ProfileApi;

public class ProfileOptions
{
    public const string SectionName = "Profile";

    public AvatarOptions Avatar { get; set; } = new();
    public AddressOptions Addresses { get; set; } = new();
    public ClosureOptions Closure { get; set; } = new();
    public CacheOptions Cache { get; set; } = new();
    public bool ExportEnabled { get; set; } = true;
}

public class AvatarOptions
{
    public long MaxBytes { get; set; } = 1_048_576;
    public int MaxEdgePixels { get; set; } = 1024;
    public string[] AllowedTypes { get; set; } = { "image/jpeg", "image/png" };
}

public class AddressOptions
{
    public int MaxPerCustomer { get; set; } = 10;
    public string DefaultCountry { get; set; } = "NL";
}

public class ClosureOptions
{
    public int GraceDays { get; set; } = 14;
    public bool AllowReactivation { get; set; } = true;
}

public class CacheOptions
{
    public int ProfileSeconds { get; set; } = 120;
}

public static class ProfileOptionsReader
{
    public static ProfileOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty(ProfileOptions.SectionName, out var section)) return new ProfileOptions();
        return section.Deserialize<ProfileOptions>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new ProfileOptions();
    }
}
