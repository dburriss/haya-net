namespace Shop.Shipping.ShipmentApi;

public record BoardHealth(bool Ok, string Message);

public class ShipmentBoardCheck(IShipmentReports reports)
{
    public async Task<BoardHealth> Run(CancellationToken ct = default)
    {
        var counts = await reports.CountByStatus(ct);
        var exceptions = counts.GetValueOrDefault(ShipmentStatus.Exception);
        var total = counts.Values.Sum();

        // More than one shipment in twenty in Exception means a carrier is probably down.
        return total > 0 && exceptions * 20 > total
            ? new BoardHealth(false, $"{exceptions} of {total} shipments are in Exception")
            : new BoardHealth(true, "ok");
    }
}
