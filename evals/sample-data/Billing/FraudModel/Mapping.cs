using System.Text.Json;

namespace Shop.Billing.FraudModel;

/// <summary>Reply for operators calling Describe.</summary>
public record ModelView(string Version, double Bias, IReadOnlyDictionary<string, double> Weights);

/// <summary>Row in the drift report.</summary>
public record PredictionSummary(string Version, double Probability, DateTimeOffset At);

/// <summary>Flat export of a logged prediction.</summary>
public record PredictionSnapshot(string Version, double Probability, string Features, string At);

public static class ModelMapper
{
    public static ModelView ToView(string version, Weights weights) => new(version, weights.Bias, weights.ByFeature);

    public static PredictionSummary ToSummary(PredictionRow row) => new(row.Version, Math.Round(row.Probability, 4), row.At);

    public static PredictionSnapshot ToSnapshot(PredictionRow row) => new(row.Version, row.Probability, row.FeaturesJson, row.At.ToString("O"));

    public static PredictionRow ToRow(string version, PredictRequest request, double probability, DateTimeOffset now) =>
        new(version, probability, JsonSerializer.Serialize(request.Features), now);
}
