namespace Shop.Warehouse.StockReservation;

public enum ProbeState
{
    Ok,
    Warn,
    Fail
}

public record ProbeResult(string Name, ProbeState State, string? Note = null);

public class OpenHoldsProbe(IHoldStore holds)
{
    // More open holds than this usually means a checkout is not releasing after a failed payment.
    private const long WarnAbove = 25_000;

    public async Task<ProbeResult> Check(CancellationToken ct = default)
    {
        try
        {
            var open = await holds.OpenCount(ct);
            return open > WarnAbove
                ? new ProbeResult("open-holds", ProbeState.Warn, $"{open} open holds")
                : new ProbeResult("open-holds", ProbeState.Ok);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new ProbeResult("open-holds", ProbeState.Fail, ex.Message);
        }
    }
}
