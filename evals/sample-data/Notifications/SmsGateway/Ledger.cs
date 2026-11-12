using System.Text.Json;

namespace Shop.Notifications.SmsGateway;

public record LedgerEntry(string RequestId, string Phone, SmsOutcome Outcome, DateTimeOffset At);

public interface IMessageLedger
{
    Task Append(LedgerEntry entry, CancellationToken ct = default);

    Task<IReadOnlyList<LedgerEntry>> ReadDay(DateOnly day, CancellationToken ct = default);
}

/// <summary>One JSON-lines file per day. Cheap to keep and easy to grep during an incident.</summary>
public class JsonLinesLedger(SmsOptions options) : IMessageLedger
{
    public async Task Append(LedgerEntry entry, CancellationToken ct = default)
    {
        Directory.CreateDirectory(options.Ledger.Directory);
        var path = PathFor(DateOnly.FromDateTime(entry.At.UtcDateTime));
        await File.AppendAllTextAsync(path, JsonSerializer.Serialize(entry) + Environment.NewLine, ct);
    }

    public async Task<IReadOnlyList<LedgerEntry>> ReadDay(DateOnly day, CancellationToken ct = default)
    {
        var path = PathFor(day);
        if (!File.Exists(path)) return [];

        var lines = await File.ReadAllLinesAsync(path, ct);
        return lines
            .Where(l => l.Length > 0)
            .Select(l => JsonSerializer.Deserialize<LedgerEntry>(l))
            .OfType<LedgerEntry>()
            .ToList();
    }

    private string PathFor(DateOnly day) => Path.Combine(options.Ledger.Directory, $"sms-{day:yyyyMMdd}.jsonl");
}
