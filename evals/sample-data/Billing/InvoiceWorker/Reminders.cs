using System.Text.Json;

namespace Shop.Billing.InvoiceWorker;

/// <summary>When unpaid invoices are chased; the defaults apply when a key is absent.</summary>
public class ReminderOptions
{
    public const string Section = "Reminders";

    public int FirstAfterDays { get; init; } = 7;
    public int RepeatEveryDays { get; init; } = 7;
}

public static class ReminderSettings
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static ReminderOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(ReminderOptions.Section, out var section)
            ? JsonSerializer.Deserialize<ReminderOptions>(section.GetRawText(), Json) ?? new ReminderOptions()
            : new ReminderOptions();
    }
}

public class ReminderSchedule(ReminderOptions options)
{
    public bool IsDue(DateOnly dueDate, DateOnly today, DateOnly? lastReminder) =>
        lastReminder is null
            ? today >= dueDate.AddDays(options.FirstAfterDays)
            : today >= lastReminder.Value.AddDays(options.RepeatEveryDays);
}
