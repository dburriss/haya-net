namespace Shop.Billing.FraudModel;

public class ModelServingOptions
{
    public const string Section = "Model";

    public string ActiveVersion { get; set; } = "v4";
    public string? ShadowVersion { get; set; }
    public int MaxFeatures { get; set; } = 32;
    public int WarmupPredictions { get; set; } = 20;
    public int LogEveryNth { get; set; } = 50;
}

public class StorageOptions
{
    public const string Section = "Storage";

    public string WeightsBucket { get; set; } = "shop-fraud-weights-dev";
    public string ReloadCron { get; set; } = "0 */6 * * *";
}

public class ModelSettings
{
    public ModelServingOptions Model { get; set; } = new();
    public StorageOptions Storage { get; set; } = new();
    public Dictionary<string, bool> Features { get; set; } = new();
}
