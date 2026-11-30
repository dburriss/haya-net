using System.Text.RegularExpressions;

namespace Shop.Identity.ProfileApi;

public static class ProfileRules
{
    public const int MaxDisplayNameLength = 40;
    private const int MinDisplayNameLength = 2;

    private static readonly HashSet<string> SupportedLocales = new(StringComparer.OrdinalIgnoreCase)
    {
        "en-GB", "en-US", "nl-NL", "de-DE", "fr-FR"
    };

    private static readonly Regex NamePattern = new(@"^[\p{L}\p{N}]([\p{L}\p{N} '\-]*[\p{L}\p{N}])?$", RegexOptions.Compiled);

    public static IReadOnlyList<string> Validate(ProfileUpdate update)
    {
        var problems = new List<string>();
        var name = update.DisplayName.Trim();
        if (name.Length < MinDisplayNameLength || name.Length > MaxDisplayNameLength || !NamePattern.IsMatch(name))
            problems.Add($"Display name must be {MinDisplayNameLength} to {MaxDisplayNameLength} letters, digits, spaces, apostrophes or hyphens");

        if (!SupportedLocales.Contains(update.Locale))
            problems.Add($"Locale {update.Locale} is not supported");
        return problems;
    }
}
