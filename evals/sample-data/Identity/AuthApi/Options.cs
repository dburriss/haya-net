using System.Text.Json;

namespace Shop.Identity.AuthApi;

/// <summary>Settings for the sign-in service. Every default here can be overridden from appsettings.json.</summary>
public class AuthOptions
{
    public const string SectionName = "Auth";

    public TokenOptions Tokens { get; set; } = new();
    public PasswordResetOptions PasswordReset { get; set; } = new();
    public LockoutOptions Lockout { get; set; } = new();
    public SweeperOptions Sweeper { get; set; } = new();
    public FeatureOptions Features { get; set; } = new();
}

public class TokenOptions
{
    public string Issuer { get; set; } = "https://auth.shop.example";
    public string Audience { get; set; } = "shop-web";
    public int AccessMinutes { get; set; } = 15;
    public int RefreshDays { get; set; } = 14;
    public int ClockSkewSeconds { get; set; } = 30;
}

public class PasswordResetOptions
{
    public int LinkLifetimeMinutes { get; set; } = 30;
    public int MaxOutstandingLinks { get; set; } = 3;
    public string LinkTemplate { get; set; } = "https://www.shop.example/account/reset?token={0}";
}

public class LockoutOptions
{
    public int MaxFailures { get; set; } = 10;
    public int WindowMinutes { get; set; } = 30;
    public int StepUpAfterFailures { get; set; } = 3;
}

public class SweeperOptions
{
    public int IntervalMinutes { get; set; } = 10;
    public int BatchSize { get; set; } = 500;
    public int MaxAttempts { get; set; } = 4;
}

public class FeatureOptions
{
    public bool StepUpChallenge { get; set; } = true;
    public bool PasswordHistory { get; set; } = true;
    public bool LegacyMd5Fallback { get; set; }
    public bool RiskScoring { get; set; } = true;
}

public static class AuthOptionsLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Reads the Auth section of an appsettings document. A missing section gives the defaults.</summary>
    public static AuthOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty(AuthOptions.SectionName, out var section)) return new AuthOptions();
        return section.Deserialize<AuthOptions>(JsonOptions) ?? new AuthOptions();
    }

    public static AuthOptions Load(string environment, string directory)
    {
        var baseFile = Path.Combine(directory, "appsettings.json");
        var options = File.Exists(baseFile) ? Parse(File.ReadAllText(baseFile)) : new AuthOptions();
        var envFile = Path.Combine(directory, $"appsettings.{environment}.json");
        if (!File.Exists(envFile)) return options;

        // Environment files replace whole sections, they are not merged property by property.
        var overlay = Parse(File.ReadAllText(envFile));
        return overlay;
    }

    public static IReadOnlyList<string> Validate(AuthOptions options)
    {
        var problems = new List<string>();
        if (options.Tokens.AccessMinutes is < 1 or > 60) problems.Add("Tokens.AccessMinutes must be between 1 and 60");
        if (options.Tokens.RefreshDays < 1) problems.Add("Tokens.RefreshDays must be positive");
        if (options.PasswordReset.LinkLifetimeMinutes < 5) problems.Add("PasswordReset.LinkLifetimeMinutes must be at least 5");
        if (options.Lockout.StepUpAfterFailures >= options.Lockout.MaxFailures)
            problems.Add("Lockout.StepUpAfterFailures must be lower than Lockout.MaxFailures");
        return problems;
    }
}
