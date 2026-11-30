namespace Shop.Billing.FraudModel;

public record WeightsFile(string Version, double Bias, Dictionary<string, double> Features);

/// <summary>Picks up newly fitted weights published to the bucket by the data science pipeline.</summary>
public class WeightsReloadJob(StorageOptions storage, ModelEventLog log)
{
    public string Bucket => storage.WeightsBucket;

    public Weights? Load(WeightsFile file, DateTimeOffset now)
    {
        if (file.Features.Count == 0) return null;
        log.Add(new WeightsLoaded(file.Version, now));
        return new Weights { Bias = file.Bias, ByFeature = file.Features };
    }
}
