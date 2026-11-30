namespace Shop.Shipping.ShipmentApi;

/// <summary>Row of the dispatch board. Similar to <see cref="Shipment"/> but without carrier details.</summary>
public record ShipmentSummary(string OrderId, string Status, int Parcels);

public record ShipmentSnapshot(Guid Id, ShipmentStatus Status, DateTimeOffset At);

public record ShipmentView(string OrderId, string Label, bool Final);

public static class ShipmentMapper
{
    public static ShipmentView ToView(Shipment shipment) =>
        new(shipment.OrderId, $"{shipment.Status} via {(shipment.Carrier.Length == 0 ? "unassigned" : shipment.Carrier)}",
            StatusMachine.IsFinal(shipment.Status));

    public static ShipmentSummary ToSummary(IGrouping<string, ShipmentListItem> group) =>
        new(group.Key, group.OrderByDescending(i => i.CreatedAt).First().Status.ToString(), group.Count());

    public static ShipmentSnapshot ToSnapshot(ShipmentListItem item) => new(item.Id, item.Status, item.CreatedAt);

    public static CarrierBookingRequest ToBooking(CreateShipmentRequest request) =>
        new(request.OrderId, Parcel.BillableWeightKg(request.WeightGrams), request.Destination);
}
