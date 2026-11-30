using System.Text.Json;

namespace Shop.Billing.PaymentsApi;

/// <summary>Settings for notifying merchants about a payment outcome; the defaults apply when a key is absent.</summary>
public class WebhookOptions
{
    public const string Section = "Webhooks";

    public int MaxRedeliveries { get; init; } = 3;
    public int BackoffSeconds { get; init; } = 60;
}

public static class WebhookSettings
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static WebhookOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(WebhookOptions.Section, out var section)
            ? JsonSerializer.Deserialize<WebhookOptions>(section.GetRawText(), Json) ?? new WebhookOptions()
            : new WebhookOptions();
    }
}

/// <summary>Decides whether a merchant callback that was not acknowledged is sent again.</summary>
public class WebhookRedeliveryPolicy(WebhookOptions options)
{
    public bool ShouldRedeliver(int redeliveriesSoFar) => redeliveriesSoFar < options.MaxRedeliveries;

    public TimeSpan Delay(int redeliveriesSoFar) =>
        TimeSpan.FromSeconds(options.BackoffSeconds * Math.Pow(2, redeliveriesSoFar));
}
