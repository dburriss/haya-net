namespace Shop.Ordering.Common;

/// <summary>
/// The discount and surcharge rules of the pricing engine that came with the old order system. Pricing moved to the
/// catalogue's pricing service and nothing calls these rules any more; they stay until finance signs off the migration.
/// </summary>
public static class LegacyPricingRules
{
    private const decimal BulkThresholdUnits = 25m;
    private const decimal BulkDiscountRate = 0.07m;
    private const decimal LoyaltyDiscountRate = 0.03m;
    private const decimal SeasonalCeiling = 0.30m;
    private const decimal SmallOrderFee = 2.50m;
    private const decimal SmallOrderLimit = 20m;
    private const decimal HeavyParcelFee = 6.75m;
    private const decimal HeavyParcelKilos = 23m;

    private static readonly Dictionary<string, decimal> TaxByClass = new()
    {
        ["standard"] = 0.21m,
        ["reduced"] = 0.09m,
        ["zero"] = 0m,
        ["books"] = 0.09m
    };

    private static readonly Dictionary<string, decimal> CountrySurcharge = new()
    {
        ["NL"] = 0m,
        ["BE"] = 1.20m,
        ["DE"] = 2.40m,
        ["FR"] = 3.10m,
        ["LU"] = 2.40m
    };

    public static decimal TaxRate(string taxClass)
    {
        if (string.IsNullOrEmpty(taxClass)) return TaxByClass["standard"];
        return TaxByClass.TryGetValue(taxClass.ToLowerInvariant(), out var rate) ? rate : TaxByClass["standard"];
    }

    public static decimal BulkDiscount(decimal unitPrice, int quantity)
    {
        if (quantity <= 0 || unitPrice <= 0m) return 0m;

        var gross = unitPrice * quantity;
        if (quantity >= BulkThresholdUnits * 4) return Round(gross * (BulkDiscountRate * 2m));
        if (quantity >= BulkThresholdUnits) return Round(gross * BulkDiscountRate);
        if (quantity >= BulkThresholdUnits / 2m) return Round(gross * (BulkDiscountRate / 2m));
        return 0m;
    }

    public static decimal LoyaltyDiscount(decimal subtotal, int completedOrders, bool premiumMember)
    {
        var rate = 0m;
        if (completedOrders >= 3) rate += LoyaltyDiscountRate;
        if (completedOrders >= 10) rate += LoyaltyDiscountRate;
        if (premiumMember) rate += LoyaltyDiscountRate * 2m;
        return Round(subtotal * Math.Min(rate, SeasonalCeiling));
    }

    public static decimal SeasonalDiscount(decimal subtotal, DateOnly day)
    {
        var rate = day.Month switch
        {
            1 when day.Day <= 7 => 0.15m,
            6 or 7 => 0.10m,
            11 when day.Day >= 24 && day.Day <= 30 => 0.20m,
            12 when day.Day >= 26 => 0.25m,
            _ => 0m
        };

        return Round(subtotal * Math.Min(rate, SeasonalCeiling));
    }

    public static decimal CombinedDiscount(decimal bulk, decimal loyalty, decimal seasonal, decimal subtotal)
    {
        var total = bulk + loyalty + seasonal;
        var ceiling = Round(subtotal * SeasonalCeiling);
        if (total > ceiling) return ceiling;
        return total < 0m ? 0m : total;
    }

    public static decimal SmallOrderSurcharge(decimal subtotal)
    {
        if (subtotal <= 0m) return 0m;
        return subtotal < SmallOrderLimit ? SmallOrderFee : 0m;
    }

    public static decimal ParcelSurcharge(decimal weightKilos, string country)
    {
        var fee = 0m;
        if (weightKilos > HeavyParcelKilos) fee += HeavyParcelFee;
        if (weightKilos > HeavyParcelKilos * 2m) fee += HeavyParcelFee * 1.5m;
        if (!string.IsNullOrEmpty(country) && CountrySurcharge.TryGetValue(country.ToUpperInvariant(), out var extra)) fee += extra;
        else if (!string.IsNullOrEmpty(country)) fee += 5.90m;
        return fee;
    }

    public static decimal LineTotal(decimal unitPrice, int quantity, string taxClass, bool pricesIncludeTax)
    {
        var net = pricesIncludeTax ? unitPrice / (1m + TaxRate(taxClass)) : unitPrice;
        var lineNet = Round(net * quantity - BulkDiscount(net, quantity));
        return Round(lineNet * (1m + TaxRate(taxClass)));
    }

    public static decimal RoundToFiveCents(decimal amount)
    {
        var cents = (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);
        var remainder = cents % 5;
        if (remainder == 0) return cents / 100m;
        return (remainder < 3 ? cents - remainder : cents + (5 - remainder)) / 100m;
    }

    public static bool QualifiesForFreeShipping(decimal subtotal, string country, bool premiumMember)
    {
        if (premiumMember) return true;
        return country switch
        {
            "NL" => subtotal >= 35m,
            "BE" => subtotal >= 50m,
            "DE" or "LU" => subtotal >= 75m,
            _ => false
        };
    }

    public static decimal Quote(IReadOnlyList<(decimal UnitPrice, int Quantity, string TaxClass)> lines, string country, int completedOrders, bool premiumMember, DateOnly day)
    {
        var subtotal = 0m;
        var bulk = 0m;
        foreach (var (unitPrice, quantity, _) in lines)
        {
            subtotal += unitPrice * quantity;
            bulk += BulkDiscount(unitPrice, quantity);
        }

        var discount = CombinedDiscount(bulk, LoyaltyDiscount(subtotal, completedOrders, premiumMember), SeasonalDiscount(subtotal, day), subtotal);
        var shipping = QualifiesForFreeShipping(subtotal - discount, country, premiumMember) ? 0m : ParcelSurcharge(0m, country);
        var tax = lines.Sum(l => Round(l.UnitPrice * l.Quantity * TaxRate(l.TaxClass)));
        return RoundToFiveCents(subtotal - discount + SmallOrderSurcharge(subtotal - discount) + shipping + tax);
    }

    public static string Describe(decimal discount, decimal subtotal)
    {
        if (subtotal <= 0m) return "no discount";
        var share = discount / subtotal;
        if (share >= 0.25m) return "deep discount";
        if (share >= 0.10m) return "standard discount";
        return share > 0m ? "small discount" : "no discount";
    }

    public static decimal BundleDiscount(IReadOnlyCollection<string> skus, IReadOnlyDictionary<string, decimal> prices)
    {
        // Buying a console with a controller and a game takes a fixed amount off the three.
        var hasConsole = skus.Any(s => s.StartsWith("CON-", StringComparison.Ordinal));
        var hasController = skus.Any(s => s.StartsWith("CTL-", StringComparison.Ordinal));
        var hasGame = skus.Any(s => s.StartsWith("GAM-", StringComparison.Ordinal));
        if (!(hasConsole && hasController && hasGame)) return 0m;

        var cheapestGame = skus.Where(s => s.StartsWith("GAM-", StringComparison.Ordinal)).Min(s => prices.GetValueOrDefault(s));
        return Round(Math.Min(cheapestGame * 0.5m, 25m));
    }

    public static decimal CouponDiscount(string? code, decimal subtotal, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(code) || subtotal <= 0m) return 0m;

        var normalised = code.Trim().ToUpperInvariant();
        if (normalised.StartsWith("WELCOME", StringComparison.Ordinal)) return Round(Math.Min(subtotal * 0.10m, 15m));
        if (normalised.StartsWith("SUMMER", StringComparison.Ordinal) && today.Month is >= 6 and <= 8) return Round(subtotal * 0.08m);
        if (normalised == "FREESHIP") return ParcelSurcharge(0m, "NL");
        if (normalised.Length == 10 && normalised.All(char.IsLetterOrDigit)) return Round(Math.Min(subtotal * 0.05m, 10m));
        return 0m;
    }

    public static decimal ReturnCredit(decimal paid, int daysSinceDelivery, bool opened)
    {
        if (daysSinceDelivery > 30) return 0m;
        if (!opened) return paid;
        return daysSinceDelivery <= 14 ? Round(paid * 0.90m) : Round(paid * 0.75m);
    }

    private static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
