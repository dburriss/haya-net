using System.Text.Json;

namespace Shop.Ordering.ReturnsApi;

public class ReturnsOptions
{
    public const string Section = "Returns";

    public int MaxOpenPerCustomer { get; init; } = 5;
    public int WindowDays { get; init; } = 30;
    public decimal OpenedItemFee { get; init; } = 0.10m;
    public bool RefundShippingOnFaulty { get; init; } = true;
    public LabelOptions Labels { get; init; } = new();
    public FeatureToggles Features { get; init; } = new();
}

public class LabelOptions
{
    public string Carrier { get; init; } = "postnl";
    public int ValidDays { get; init; } = 14;
}

public class FeatureToggles
{
    public bool PrepaidLabels { get; init; } = false;
    public bool PartialReturns { get; init; } = true;
    public bool AutoRestock { get; init; } = false;
}

public static class ReturnsSettings
{
    public static ReturnsOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty(ReturnsOptions.Section, out var section)) return new ReturnsOptions();
        return JsonSerializer.Deserialize<ReturnsOptions>(section.GetRawText(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
               ?? new ReturnsOptions();
    }
}

/// <summary>Decides whether goods that came back can be sold again without inspection.</summary>
public class RestockPolicy
{
    public RestockDecision Decide(ReturnReason reason, bool opened) => (reason, opened) switch
    {
        (ReturnReason.Faulty, _) => RestockDecision.Scrap,
        (ReturnReason.ChangedMind, false) => RestockDecision.Resell,
        (ReturnReason.WrongItem, false) => RestockDecision.Resell,
        _ => RestockDecision.Inspect
    };
}

public enum RestockDecision
{
    Resell,
    Inspect,
    Scrap
}

/// <summary>Shipping is given back only when the shop caused the return.</summary>
public class ShippingRefundRule
{
    public long ShippingToRefund(ReturnReason reason, long shippingCents) =>
        reason is ReturnReason.Faulty or ReturnReason.WrongItem ? shippingCents : 0;
}

public class OpenReturnsLimit(ReturnsOptions options)
{
    public bool CanOpenAnother(int openNow) => openNow < options.MaxOpenPerCustomer;
}
