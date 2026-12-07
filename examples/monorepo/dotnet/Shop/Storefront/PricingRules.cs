using Haya;

namespace Shop.Storefront;

// No `App =` here: the Shop project declares three apps, so a class cannot be placed by its project. It is placed by what
// reaches it: CheckoutService (StorefrontApi) uses PriceList, which uses PricingRules, so PricingRules belongs to StorefrontApi.
[Responsibility(Description = "Prices a basket: discounts and delivery costs", Tags = ["pricing", "rules-engine"])]
public class PricingRules
{
    public int Total(int amountInCents) => amountInCents;
}

// Not annotated: the walk goes through it (ADR018) from CheckoutService to PricingRules.
public class PriceList(PricingRules rules, DiscountCodes codes)
{
    public int Total(int amountInCents) => rules.Total(amountInCents) - codes.Discount("", amountInCents);
}
