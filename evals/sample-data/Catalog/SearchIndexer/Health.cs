namespace Shop.Catalog.SearchIndexer;

public record LagReading(TimeSpan Lag, long Behind);

public class LagCheck(TimeSpan alarmAfter)
{
    public bool Unhealthy(LagReading reading) => reading.Lag > alarmAfter;

    public string Message(LagReading reading) =>
        $"{reading.Behind} messages behind, oldest {reading.Lag.TotalSeconds:0}s";
}
