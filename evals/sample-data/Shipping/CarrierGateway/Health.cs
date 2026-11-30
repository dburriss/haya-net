namespace Shop.Shipping.CarrierGateway;

public enum CarrierHealth
{
    Up,
    Slow,
    Down
}

public record CarrierProbeResult(Carrier Carrier, CarrierHealth Health, TimeSpan Elapsed);

public class CarrierProbe(HttpClient http, Carrier carrier, string path)
{
    private static readonly TimeSpan SlowAfter = TimeSpan.FromSeconds(2);

    public async Task<CarrierProbeResult> Run(CancellationToken ct = default)
    {
        var started = DateTimeOffset.UtcNow;
        try
        {
            using var response = await http.GetAsync(path, ct);
            var elapsed = DateTimeOffset.UtcNow - started;
            if (!response.IsSuccessStatusCode) return new CarrierProbeResult(carrier, CarrierHealth.Down, elapsed);
            return new CarrierProbeResult(carrier, elapsed > SlowAfter ? CarrierHealth.Slow : CarrierHealth.Up, elapsed);
        }
        catch (HttpRequestException)
        {
            return new CarrierProbeResult(carrier, CarrierHealth.Down, DateTimeOffset.UtcNow - started);
        }
    }
}
