namespace Shop.Identity.ProfileApi;

/// <summary>Public card shown next to reviews.</summary>
public record ProfileSummary(string UserId, string DisplayName, string Initials);

/// <summary>Copy of a profile stored with an order.</summary>
public record ProfileSnapshot(string UserId, string DisplayName, string Locale, DateTimeOffset TakenAt);

public record AddressDto(string Id, string Label, string Line1, string PostalCode, string City, string Country, bool IsDefault);

public static class ProfileMapper
{
    public static ProfileSummary ToSummary(ProfileView view) =>
        new(view.UserId, view.DisplayName, DisplayNames.Initials(view.DisplayName));

    public static ProfileSnapshot ToSnapshot(ProfileView view, DateTimeOffset now) =>
        new(view.UserId, view.DisplayName, view.Locale, now);

    public static AddressDto ToDto(AddressEntry entry) =>
        new(entry.Id, entry.Label, entry.Line1, entry.PostalCode, entry.City, entry.Country, entry.IsDefault);

    public static AddressEntry ToEntry(string userId, AddressDto dto) =>
        new(dto.Id, userId, dto.Label, dto.Line1, dto.PostalCode.ToUpperInvariant(), dto.City, dto.Country.ToUpperInvariant(), dto.IsDefault);
}
