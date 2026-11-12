namespace Shop.Ordering.OrderReadModel;

public record AdminReply(int Status, object Body);

/// <summary>Small admin surface so on-call can poke the projector without a deploy.</summary>
public static class AdminEndpoints
{
    public static async Task<AdminReply> RunOnce(OrderReadModel projector)
    {
        var handled = await projector.RunOnce();
        return new AdminReply(200, new { handled });
    }

    public static AdminReply Lag(LagProbe probe, LagSample sample) =>
        new(200, new { state = probe.Evaluate(sample, DateTimeOffset.UtcNow).ToString(), lag = OffsetMath.Lag(sample.HighWatermark, sample.Committed) });

    public static AdminReply Parked(ParkingLot lot) =>
        new(200, lot.Items.Select(p => new { p.OrderId, p.Offset, p.Reason }));
}
