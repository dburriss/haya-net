using System.Text.Json;

namespace Shop.Ordering.BasketApi;

/// <summary>Settings bound from appsettings.json. The defaults below apply when a key is missing.</summary>
public class BasketOptions
{
    public const string Section = "Basket";

    public string DefaultCurrency { get; init; } = "EUR";
    public int MaxLineNoteLength { get; init; } = 140;
    public TimeSpan PricingDeadline { get; init; } = TimeSpan.FromMilliseconds(800);
    public decimal MinimumOrderValue { get; init; } = 0m;
    public CacheOptions Cache { get; init; } = new();
    public FeatureFlags Features { get; init; } = new();
    public DiscountOptions Discounts { get; init; } = new();
}

public class CacheOptions
{
    public int WriteRetries { get; init; } = 2;
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(50);
    public string KeyPrefix { get; init; } = "basket";
}

public class DiscountOptions
{
    public int CeilingPercent { get; init; } = 35;
    public bool StackWithSale { get; init; } = false;
}

public class FeatureFlags
{
    public bool MergeGuestBasket { get; init; } = true;
    public bool ShowStaleBadge { get; init; } = true;
    public bool BundleSuggestions { get; init; } = false;
}

/// <summary>Reads the Basket section of an appsettings file without pulling in a configuration framework.</summary>
public static class AppSettingsReader
{
    public static BasketOptions Load(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty(BasketOptions.Section, out var section)) return new BasketOptions();
        return JsonSerializer.Deserialize<BasketOptions>(section.GetRawText(), SerializerOptions) ?? new BasketOptions();
    }

    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };
}

/// <summary>How long a quoted unit price may be shown before the basket asks pricing again.</summary>
public class PriceFreshnessPolicy
{
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromMinutes(5);

    public bool NeedsRefresh(DateTimeOffset pricedAt, DateTimeOffset now) => now - pricedAt > MaxAge;
}

/// <summary>Promotion codes are capped so that stacked offers cannot take a product below cost.</summary>
public class DiscountPolicy(DiscountOptions options)
{
    public const int HardCeilingPercent = 35;

    public int Clamp(int requestedPercent) =>
        Math.Clamp(requestedPercent, 0, Math.Min(HardCeilingPercent, options.CeilingPercent));

    public Money Apply(Money amount, int percent) =>
        amount with { Amount = Math.Round(amount.Amount * (100 - Clamp(percent)) / 100m, 2, MidpointRounding.ToEven) };
}
