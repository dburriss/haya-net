using System.Text.Json;

namespace Shop.Notifications.EmailGateway;

public record EmailLedgerEntry(string RequestId, string To, EmailOutcome Outcome, DateTimeOffset At);

public interface IEmailLedger
{
    Task Append(EmailLedgerEntry entry, CancellationToken ct = default);

    Task<IReadOnlyList<EmailLedgerEntry>> ReadAll(CancellationToken ct = default);
}

public class FileEmailLedger(string path) : IEmailLedger
{
    public async Task Append(EmailLedgerEntry entry, CancellationToken ct = default) =>
        await File.AppendAllTextAsync(path, JsonSerializer.Serialize(entry) + "\n", ct);

    public async Task<IReadOnlyList<EmailLedgerEntry>> ReadAll(CancellationToken ct = default)
    {
        if (!File.Exists(path)) return [];
        var lines = await File.ReadAllLinesAsync(path, ct);
        return lines.Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<EmailLedgerEntry>(l)).OfType<EmailLedgerEntry>().ToList();
    }
}
