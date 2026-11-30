namespace Shop.Warehouse.PickingApp;

public record DeviceStatus(string Device, bool Online, TimeSpan SinceLastSeen);

public class FloorHealth(PickSessionStore sessions)
{
    // Devices that have not called in for this long are reported as offline on the supervisor screen.
    private static readonly TimeSpan OfflineAfter = TimeSpan.FromMinutes(3);

    public IReadOnlyList<DeviceStatus> Report(IReadOnlyDictionary<string, DateTimeOffset> lastSeen, DateTimeOffset now) =>
        lastSeen
            .Select(d => new DeviceStatus(d.Key, now - d.Value < OfflineAfter, now - d.Value))
            .OrderBy(d => d.Device, StringComparer.Ordinal)
            .ToList();

    public string Headline(IReadOnlyList<DeviceStatus> devices) =>
        $"{devices.Count(d => d.Online)}/{devices.Count} scanners online, {sessions.OpenCount} pick lists open";
}
