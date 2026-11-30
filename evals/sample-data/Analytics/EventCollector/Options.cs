using System.Text.Json;

namespace Shop.Analytics.EventCollector;

/// <summary>Settings for one collection cycle. Bound from the "Collector" section of appsettings.json.</summary>
public sealed class CollectorOptions
{
    public const string SectionName = "Collector";

    /// <summary>Pause between two cycles when the previous one found nothing to do.</summary>
    public int PollIntervalSeconds { get; set; } = 30;

    /// <summary>Longest a single cycle may run before it is abandoned.</summary>
    public int CycleTimeoutSeconds { get; set; } = 120;

    public string ConsumerGroup { get; set; } = "analytics-collector";

    public string[] RedactFields { get; set; } = ["email"];

    public int DedupWindow { get; set; } = 10_000;

    public RetryOptions Retry { get; set; } = new();

    public FlagOptions Flags { get; set; } = new();

    public TimeSpan PollInterval => TimeSpan.FromSeconds(PollIntervalSeconds);

    public TimeSpan CycleTimeout => TimeSpan.FromSeconds(CycleTimeoutSeconds);
}

public sealed class RetryOptions
{
    public int MaxAttempts { get; set; } = 5;

    public int BaseDelayMs { get; set; } = 200;

    public int MaxDelaySeconds { get; set; } = 30;
}

public sealed class FlagOptions
{
    public bool DeduplicateOrders { get; set; } = true;

    public bool RedactPayloads { get; set; } = true;

    public bool ShadowCatalogV2 { get; set; }

    /// <summary>Fraction of catalogue changes that are kept, 1.0 keeps all of them.</summary>
    public double CatalogSampleRate { get; set; } = 1.0;
}

/// <summary>Reads <see cref="CollectorOptions"/> from the JSON files shipped next to the binary.</summary>
public static class CollectorSettingsLoader
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static CollectorOptions Load(string environment, string directory)
    {
        var options = new CollectorOptions();
        Overlay(options, Path.Combine(directory, "appsettings.json"));
        Overlay(options, Path.Combine(directory, $"appsettings.{environment}.json"));
        return options;
    }

    private static void Overlay(CollectorOptions target, string path)
    {
        if (!File.Exists(path)) return;

        using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        if (!document.RootElement.TryGetProperty(CollectorOptions.SectionName, out var section)) return;

        // Properties present in the file replace the defaults; the rest stay as they are.
        var patched = JsonSerializer.Deserialize<CollectorOptions>(section.GetRawText(), Json);
        if (patched is null) return;

        foreach (var property in section.EnumerateObject())
        {
            switch (property.Name.ToLowerInvariant())
            {
                case "pollintervalseconds": target.PollIntervalSeconds = patched.PollIntervalSeconds; break;
                case "cycletimeoutseconds": target.CycleTimeoutSeconds = patched.CycleTimeoutSeconds; break;
                case "consumergroup": target.ConsumerGroup = patched.ConsumerGroup; break;
                case "redactfields": target.RedactFields = patched.RedactFields; break;
                case "dedupwindow": target.DedupWindow = patched.DedupWindow; break;
                case "retry": target.Retry = patched.Retry; break;
                case "flags": target.Flags = patched.Flags; break;
            }
        }
    }
}
