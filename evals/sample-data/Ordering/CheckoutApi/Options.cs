using System.Text.Json;

namespace Shop.Ordering.CheckoutApi;

/// <summary>Settings bound from appsettings.json; the property defaults apply when a key is absent.</summary>
public class CheckoutOptions
{
    public const string Section = "Checkout";

    public PaymentsOptions Payments { get; init; } = new();
    public FraudOptions Fraud { get; init; } = new();
    public GuardOptions Guard { get; init; } = new();
    public bool RequireStepUpForNewCards { get; init; } = false;
    public string[] AcceptedCurrencies { get; init; } = ["EUR", "GBP"];
}

public class PaymentsOptions
{
    public int TimeoutSeconds { get; init; } = 5;
    public int MaxAttempts { get; init; } = 3;
    public string StatementDescriptor { get; init; } = "SHOP ORDER";
}

public class FraudOptions
{
    public double DeclineAt { get; init; } = 0.85;
    public double ChallengeAt { get; init; } = 0.60;
    public int ScoreCacheSeconds { get; init; } = 0;
}

public class GuardOptions
{
    public int DuplicateWindowSeconds { get; init; } = 20;
}

public static class CheckoutSettings
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static CheckoutOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(CheckoutOptions.Section, out var section)
            ? JsonSerializer.Deserialize<CheckoutOptions>(section.GetRawText(), Json) ?? new CheckoutOptions()
            : new CheckoutOptions();
    }

    public static TimeSpan PaymentTimeout(CheckoutOptions options) => TimeSpan.FromSeconds(options.Payments.TimeoutSeconds);
}

/// <summary>A payment token is only good for a short while after the browser obtained it.</summary>
public class TokenLifetimePolicy
{
    public TimeSpan Lifetime { get; init; } = TimeSpan.FromMinutes(10);

    public bool IsExpired(DateTimeOffset issuedAt, DateTimeOffset now) => now - issuedAt >= Lifetime;
}

/// <summary>A customer who fails the challenge is allowed one more go, then the checkout is closed.</summary>
public class StepUpPolicy
{
    public int MaxAttempts { get; init; } = 2;

    public bool CanTryAgain(int attemptsSoFar) => attemptsSoFar < MaxAttempts;
}

/// <summary>Swallows the second submit of the same basket, as happens when the pay button is double clicked.</summary>
public class SubmissionGuard(GuardOptions options, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, DateTimeOffset> _seen = new();

    public bool TryEnter(string basketId)
    {
        var now = clock();
        var window = TimeSpan.FromSeconds(options.DuplicateWindowSeconds);
        foreach (var stale in _seen.Where(e => now - e.Value > window).Select(e => e.Key).ToList()) _seen.Remove(stale);
        return _seen.TryAdd(basketId, now);
    }

    public void Leave(string basketId) => _seen.Remove(basketId);
}
