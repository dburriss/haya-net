namespace Shop.Ordering.CheckoutApi;

/// <summary>Shipping fee for the delivery country and basket value.</summary>
public class ShippingFeeTable
{
    public const long FreeShippingFromCents = 5_000;

    private static readonly Dictionary<string, long> Base = new()
    {
        ["NL"] = 395,
        ["BE"] = 495,
        ["DE"] = 595
    };

    public Cents FeeFor(string country, Cents basketValue)
    {
        if (basketValue.Value >= FreeShippingFromCents) return Cents.Zero;
        return new Cents(Base.GetValueOrDefault(country, 995));
    }
}

public class SurchargeCalculator(CheckoutOptions options)
{
    private static readonly Dictionary<CardBrand, decimal> Rates = new()
    {
        [CardBrand.Amex] = 0.015m,
        [CardBrand.Visa] = 0m,
        [CardBrand.Mastercard] = 0m
    };

    public Cents For(CardBrand brand, Cents amount) =>
        options.Payments.StatementDescriptor.Length == 0 ? Cents.Zero : Cents.FromDecimal(amount.ToDecimal() * Rates.GetValueOrDefault(brand, 0.005m));
}

public record Quote(Cents Items, Cents Shipping, Cents Surcharge)
{
    public Cents Total => Items + Shipping + Surcharge;
}

public class QuoteBuilder(ShippingFeeTable shipping, SurchargeCalculator surcharges)
{
    public Quote Build(Cents items, string country, CardBrand brand) =>
        new(items, shipping.FeeFor(country, items), surcharges.For(brand, items));
}

public static class RiskHints
{
    public static bool LooksLikeBulkBuy(IReadOnlyList<(string Sku, int Quantity)> lines) =>
        lines.Count == 1 && lines[0].Quantity >= 10;

    public static bool FirstOrderOverLimit(bool firstOrder, Cents amount) => firstOrder && amount.Value > 75_000;
}

public class PaymentMethodMenu
{
    public IReadOnlyList<string> For(string country, Cents amount)
    {
        var methods = new List<string> { "card" };
        if (country == "NL") methods.Add("ideal");
        if (country == "BE") methods.Add("bancontact");
        if (amount.Value >= 10_000 && country is "NL" or "DE") methods.Add("invoice");
        return methods;
    }
}
