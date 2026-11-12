namespace Shop.Shipping.ShipmentApi;

public static class StatusMachine
{
    // Delivered is final. A shipment in Exception can only be booked again, it never jumps straight to Ready.
    private static readonly Dictionary<ShipmentStatus, ShipmentStatus[]> Allowed = new()
    {
        [ShipmentStatus.Created] = [ShipmentStatus.Booked, ShipmentStatus.Exception],
        [ShipmentStatus.Booked] = [ShipmentStatus.Ready, ShipmentStatus.Exception],
        [ShipmentStatus.Ready] = [ShipmentStatus.Collected, ShipmentStatus.Exception],
        [ShipmentStatus.Collected] = [ShipmentStatus.Delivered, ShipmentStatus.Exception],
        [ShipmentStatus.Exception] = [ShipmentStatus.Booked],
        [ShipmentStatus.Delivered] = []
    };

    public static bool CanMove(ShipmentStatus from, ShipmentStatus to) => Allowed[from].Contains(to);

    public static ShipmentStatus Advance(ShipmentStatus from, ShipmentStatus to) =>
        CanMove(from, to) ? to : throw new IllegalTransitionException(from, to);

    public static IReadOnlyList<ShipmentStatus> Next(ShipmentStatus from) => Allowed[from];

    public static bool IsFinal(ShipmentStatus status) => Allowed[status].Length == 0;
}
