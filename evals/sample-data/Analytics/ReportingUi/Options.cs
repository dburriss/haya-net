using System.Text.Json;

namespace Shop.Analytics.ReportingUi;

/// <summary>Settings for the reporting site. Bound from the "Reporting" section of appsettings.json.</summary>
public sealed class ReportingOptions
{
    public const string SectionName = "Reporting";

    public int DashboardCacheMinutes { get; set; } = 10;

    public int TileTimeoutSeconds { get; set; } = 45;

    public int DigestHourUtc { get; set; } = 7;

    public int ExportRowLimit { get; set; } = 25_000;

    public string[] AllowedRoles { get; set; } = ["analyst", "finance"];

    public ReportingFlags Flags { get; set; } = new();
}

public sealed class ReportingFlags
{
    public bool ScheduledDigests { get; set; } = true;

    public bool NewTileLayout { get; set; }

    public bool AllowCsvExport { get; set; } = true;
}

public static class ReportingSettingsLoader
{
    public static ReportingOptions Load(string environment, string directory)
    {
        var options = new ReportingOptions();
        foreach (var file in new[] { "appsettings.json", $"appsettings.{environment}.json" })
        {
            var path = Path.Combine(directory, file);
            if (!File.Exists(path)) continue;

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.TryGetProperty(ReportingOptions.SectionName, out var section))
                options = JsonSerializer.Deserialize<ReportingOptions>(section.GetRawText(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? options;
        }

        return options;
    }
}
