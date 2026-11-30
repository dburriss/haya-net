namespace Shop.Catalog.ProductImporter;

public record ImportHealth(bool LastRunAborted, TimeSpan SinceLastRun);

public class ImportProbe(TimeSpan staleAfter)
{
    public bool Healthy(ImportHealth health) => !health.LastRunAborted && health.SinceLastRun < staleAfter;
}
