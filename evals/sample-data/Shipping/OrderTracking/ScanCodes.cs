namespace Shop.Shipping.OrderTracking;

public enum ScanStage
{
    Label,
    Transit,
    Delivery,
    Problem
}

public static class ScanCodes
{
    private static readonly Dictionary<string, (ScanStage Stage, string Text)> Known = new()
    {
        ["LBL"] = (ScanStage.Label, "Label created"),
        ["PUP"] = (ScanStage.Transit, "Picked up by the carrier"),
        ["HUB"] = (ScanStage.Transit, "Arrived at sorting centre"),
        ["OFD"] = (ScanStage.Delivery, "Out for delivery"),
        ["DLVR"] = (ScanStage.Delivery, "Delivered"),
        ["NOH"] = (ScanStage.Problem, "Nobody home, new attempt planned"),
        ["EXC"] = (ScanStage.Problem, "Delivery problem")
    };

    public static (ScanStage Stage, string Text) Decode(string code) =>
        Known.TryGetValue(code, out var found) ? found : throw new ScanFormatException(code);

    public static bool IsKnown(string code) => Known.ContainsKey(code);

    public static IEnumerable<CarrierScan> OnlyKnown(IEnumerable<CarrierScan> scans) => scans.Where(s => IsKnown(s.Code));
}

public static class ScanHistoryPolicy
{
    // Carriers sometimes emit a scan per hub per hour. Only the most recent ones are kept and shown.
    public const int KeepLast = 25;

    public static IReadOnlyList<CarrierScan> Trim(IEnumerable<CarrierScan> scans) =>
        scans.OrderByDescending(s => s.At).Take(KeepLast).OrderBy(s => s.At).ToList();
}
