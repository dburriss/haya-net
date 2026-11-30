using System.Text.Json;

namespace Shop.Ordering.OrderReadModel;

public class ProjectorOptions
{
    public const string Section = "Projector";

    public string GroupId { get; init; } = "ordering-readmodel";
    public int PollTimeoutMs { get; init; } = 1000;
    public int MaxBatch { get; init; } = 100;
    public RetryOptions Retry { get; init; } = new();
    public LagOptions Lag { get; init; } = new();
}

public class RetryOptions
{
    public int MaxAttempts { get; init; } = 3;
    public int BackoffMs { get; init; } = 250;
}

public class LagOptions
{
    public long WarnAtOffsets { get; init; } = 5_000;
    public long FailAtOffsets { get; init; } = 10_000;
    public int IdleFailSeconds { get; init; } = 90;
}

public static class ProjectorSettings
{
    public static ProjectorOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty(ProjectorOptions.Section, out var section)) return new ProjectorOptions();
        return JsonSerializer.Deserialize<ProjectorOptions>(section.GetRawText(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
               ?? new ProjectorOptions();
    }
}

/// <summary>An event that keeps failing is parked after a few tries so it cannot block the partition forever.</summary>
public class PoisonEventPolicy(RetryOptions options)
{
    public const int MaxAttempts = 5;

    public bool ShouldPark(int failures) => failures >= Math.Max(MaxAttempts, options.MaxAttempts);

    public TimeSpan Delay(int failures) => TimeSpan.FromMilliseconds(options.BackoffMs * Math.Pow(2, Math.Min(failures, 6)));
}
