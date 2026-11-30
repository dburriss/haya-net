using System.Text.Json;

namespace Shop.Ordering.CheckoutApi;

/// <summary>Payment methods offered next to the card form; the default applies when the key is absent.</summary>
public class AlternativeMethodOptions
{
    public const string Section = "Payments";

    public string[] AlternativeMethods { get; init; } = ["applepay", "googlepay"];
}

public static class AlternativeMethodSettings
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static AlternativeMethodOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(AlternativeMethodOptions.Section, out var section)
            ? JsonSerializer.Deserialize<AlternativeMethodOptions>(section.GetRawText(), Json) ?? new AlternativeMethodOptions()
            : new AlternativeMethodOptions();
    }

    public static bool Offers(AlternativeMethodOptions options, string method) =>
        options.AlternativeMethods.Contains(method, StringComparer.OrdinalIgnoreCase);
}
