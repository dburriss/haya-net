namespace Shop.Shipping.ShipmentApi;

public record StatusChangeRequest(string OrderId, ShipmentStatus To);

public record StatusChangeResponse(string OrderId, string From, string To);

public record DispatchPreview(string OrderId, DateOnly Collection, bool NeedsCustoms);

/// <summary>Handlers for the operational endpoints used by the dispatch board and by carriers' status callbacks.</summary>
public class ShipmentOpsHandlers(
    IShipmentReports reports, ShipmentEventOutbox outbox, ShipmentOptions options, TimeProvider clock)
{
    public async Task<(int Status, object Body)> ChangeStatus(
        Guid shipmentId, ShipmentStatus current, StatusChangeRequest request, CancellationToken ct = default)
    {
        try
        {
            var next = StatusMachine.Advance(current, request.To);
            var now = clock.GetUtcNow();
            await reports.Audit(shipmentId, current, next, now, ct);

            if (options.Flags.PublishStatusEvents)
                outbox.Add(new ShipmentStatusChanged(shipmentId, current, next, now));

            ShipmentTelemetry.Transition(current, next);
            return (200, new StatusChangeResponse(request.OrderId, current.ToString(), next.ToString()));
        }
        catch (IllegalTransitionException ex)
        {
            var problem = ApiProblem.From(ex);
            return (problem.Status, problem);
        }
    }

    public DispatchPreview Preview(CreateShipmentRequest request, CustomsDeclaration? declaration)
    {
        var placed = clock.GetUtcNow();
        var collection = DispatchCalendar.CollectionFor(placed);
        if (options.Dispatch.SkipPublicHolidays) collection = DispatchHolidays.NextOpen(collection);

        CustomsRules.EnsureDeclared(request.Destination, declaration);
        return new DispatchPreview(request.OrderId, collection, CustomsRules.RequiresDeclaration(request.Destination));
    }

    public async Task<IReadOnlyDictionary<ShipmentStatus, int>> Board(CancellationToken ct = default) =>
        await reports.CountByStatus(ct);
}

public static class ShipmentRoutes
{
    public const string Create = "shipments";
    public const string Picked = "shipments/picked";
    public const string Status = "shipments/{id}/status";
    public const string Board = "board";
    public const string CarrierCallback = "callbacks/carrier";
}
