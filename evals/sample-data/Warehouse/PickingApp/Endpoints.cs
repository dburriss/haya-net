namespace Shop.Warehouse.PickingApp;

public record OpenListRequest(string OrderId, string PickerId, IReadOnlyList<PickLine> Lines);

public record ScanRequest(string OrderId, string Barcode, string PickerId);

public record ScanOutcome(string Status, string? Message, PickSummary? Summary);

/// <summary>Controller-style handlers for the picking screens. State lives in the session store, not in the page.</summary>
public class PickingScreenHandlers(
    PickSessionStore sessions, ScanDecoder decoder, PickEventTrail trail, PickingOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, PickList> _lists = new();
    private readonly Dictionary<string, IReadOnlyList<PickLine>> _lines = new();

    public ScanOutcome Open(OpenListRequest request)
    {
        try
        {
            sessions.Open(request.OrderId, request.PickerId);
        }
        catch (SessionLimitExceededException ex)
        {
            return new ScanOutcome("limit", ex.Message, null);
        }

        var merged = request.Lines.Merged().ToList();
        _lines[request.OrderId] = merged;
        _lists[request.OrderId] = new PickList(request.OrderId, merged);
        trail.Record(new PickStarted(request.OrderId, request.PickerId, clock.GetUtcNow()));
        return new ScanOutcome("opened", null, null);
    }

    public ScanOutcome Scan(ScanRequest request)
    {
        var session = sessions.Get(request.OrderId);
        var list = _lists[request.OrderId];

        if (options.Flags.RequireToteScan && session.ToteId is null)
        {
            if (!BarcodeFormats.IsToteLabel(request.Barcode))
                return new ScanOutcome("tote_first", "Scan a tote before picking", null);

            session.AssignTote(request.Barcode.Trim());
            return new ScanOutcome("tote_set", null, null);
        }

        PickScan scan;
        try
        {
            scan = decoder.Decode(request.Barcode, request.PickerId);
        }
        catch (BadBarcodeException ex)
        {
            return new ScanOutcome("bad_barcode", ex.Message, null);
        }

        var verdict = PickRules.CheckScan(list, scan);
        if (!verdict.Accepted) return new ScanOutcome("rejected", verdict.Reason, null);

        list.Record(scan.Sku, scan.Quantity);
        session.Touch(clock.GetUtcNow());
        return new ScanOutcome(list.IsComplete ? "complete" : "ok", null, PickMapper.Summarise(list, _lines[request.OrderId]));
    }

    public IReadOnlyList<PickStop> Route(IEnumerable<PickStop> stops) => WalkRoute.Order(stops, options.Route.Snake);
}

public static class PickingRoutes
{
    public const string Open = "pick/open";
    public const string Scan = "pick/scan";
    public const string Short = "pick/short";
    public const string Supervisor = "supervisor/devices";
}
