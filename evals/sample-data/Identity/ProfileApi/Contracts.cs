namespace Shop.Identity.ProfileApi;

public record ProfileUpdate(string DisplayName, string Locale, bool MarketingOptIn, int ExpectedVersion);
