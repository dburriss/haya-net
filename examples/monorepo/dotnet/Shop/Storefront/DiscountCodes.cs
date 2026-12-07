using Haya;

namespace Shop.Storefront;

// Only [Important]: no responsibility and no `App =`. It is a component because of the attribute, and placed by what reaches it:
// PriceList (reached from CheckoutService, StorefrontApi) takes it, so it belongs to StorefrontApi.
[Important(Description = "A code that is applied twice is refunded twice: keep its rules in one place", Tags = ["pricing", "discounts"])]
public class DiscountCodes
{
    public int Discount(string code, int amountInCents) => code.Length == 0 ? 0 : amountInCents / 10;
}
